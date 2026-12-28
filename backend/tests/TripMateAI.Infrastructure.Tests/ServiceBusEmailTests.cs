using Azure.Messaging.ServiceBus;
using FluentAssertions;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Functions;
using TripMateAI.Infrastructure.DependencyInjection;
using TripMateAI.Infrastructure.ExternalServices.Email;

namespace TripMateAI.Infrastructure.Tests;

public class EmailMessageSerializerTests
{
    [Fact]
    public void An_email_survives_the_round_trip()
    {
        var body = EmailMessageSerializer.ToBody(new EmailMessage("a@example.test", "Hello <b>", "<p>Hi \"there\"</p>"));
        EmailMessageSerializer.TryRead(body, out var read).Should().BeTrue();
        read.Should().Be(new EmailMessage("a@example.test", "Hello <b>", "<p>Hi \"there\"</p>"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"to":"a@example.test","subject":"s"}""")]
    [InlineData("""{"to":" ","subject":"s","htmlBody":"b"}""")]
    [InlineData("""{"to":"a@example.test","subject":"","htmlBody":"b"}""")]
    public void Anything_that_is_not_a_complete_email_is_rejected(string json)
        => EmailMessageSerializer.TryRead(BinaryData.FromString(json), out _).Should().BeFalse();
}

public class QueuedEmailSenderTests
{
    private static (QueuedEmailSender Sender, Mock<ServiceBusSender> Bus) Create()
    {
        var bus = new Mock<ServiceBusSender>();
        var client = new Mock<ServiceBusClient>();
        client.Setup(c => c.CreateSender("email")).Returns(bus.Object);
        return (new QueuedEmailSender(client.Object, Options.Create(new ServiceBusOptions { FullyQualifiedNamespace = "x.servicebus.windows.net" }), NullLogger<QueuedEmailSender>.Instance), bus);
    }

    [Fact]
    public async Task Queues_the_email_as_json_with_an_id()
    {
        var (sender, bus) = Create();
        ServiceBusMessage? sent = null;
        bus.Setup(b => b.SendMessageAsync(It.IsAny<ServiceBusMessage>(), It.IsAny<CancellationToken>())).Callback<ServiceBusMessage, CancellationToken>((m, _) => sent = m).Returns(Task.CompletedTask);

        await sender.SendAsync("to@example.test", "Subject", "<p>Body</p>");

        sent.Should().NotBeNull();
        sent!.ContentType.Should().Be("application/json");
        sent.MessageId.Should().NotBeNullOrWhiteSpace();
        EmailMessageSerializer.TryRead(sent.Body, out var read).Should().BeTrue();
        read.Should().Be(new EmailMessage("to@example.test", "Subject", "<p>Body</p>"));
    }

    [Fact]
    public async Task A_queue_problem_never_fails_the_request_that_triggered_it()
    {
        var (sender, bus) = Create();
        bus.Setup(b => b.SendMessageAsync(It.IsAny<ServiceBusMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ServiceBusException("down", ServiceBusFailureReason.ServiceCommunicationProblem));

        await FluentActions.Awaiting(() => sender.SendAsync("to@example.test", "s", "b")).Should().NotThrowAsync();
    }

    [Fact]
    public async Task Cancellation_is_not_swallowed()
    {
        var (sender, bus) = Create();
        bus.Setup(b => b.SendMessageAsync(It.IsAny<ServiceBusMessage>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException());
        await FluentActions.Awaiting(() => sender.SendAsync("to@example.test", "s", "b")).Should().ThrowAsync<OperationCanceledException>();
    }
}

public class EmailSenderSelectionTests
{
    private static ServiceProvider Build(string? smtpHost, string? busNamespace)
    {
        var settings = new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = "Server=.;Database=x;Trusted_Connection=True;TrustServerCertificate=True" };
        if (smtpHost is not null) settings["Email:Smtp:Host"] = smtpHost;
        if (busNamespace is not null) settings["ServiceBus:FullyQualifiedNamespace"] = busNamespace;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Mock.Of<ICurrentUser>());
        services.AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return services.BuildServiceProvider();
    }

    [Fact] public void Without_service_bus_the_api_sends_directly() => Build("smtp.example.test", null).GetRequiredService<IEmailSender>().Should().BeOfType<SmtpEmailSender>();
    [Fact] public void With_service_bus_the_api_only_queues() => Build("smtp.example.test", "x.servicebus.windows.net").GetRequiredService<IEmailSender>().Should().BeOfType<QueuedEmailSender>();
    [Fact] public void Nothing_configured_sends_nothing() => Build(null, null).GetRequiredService<IEmailSender>().Should().BeOfType<NullEmailSender>();

    [Fact]
    public void The_smtp_sender_is_still_available_for_the_queue_consumer()
        => Build("smtp.example.test", "x.servicebus.windows.net").GetRequiredService<SmtpEmailSender>().Should().NotBeNull();
}

public class SmtpDeliveryTests
{
    private static SmtpEmailSender Create(int port) => new(Options.Create(new SmtpOptions { Host = "127.0.0.1", Port = port, EnableSsl = false, FromAddress = "from@example.test", TimeoutSeconds = 5 }),
        NullLogger<SmtpEmailSender>.Instance);

    [Fact]
    public async Task Deliver_sends_the_message_and_strips_header_injection_from_the_subject()
    {
        using var server = new FakeSmtpServer();
        await Create(server.Port).DeliverAsync("to@example.test", "Hello\r\nBcc: evil@example.test", "<p>Body</p>");

        server.Messages.Should().ContainSingle();
        var headers = server.Messages[0].Split("\r\n\r\n", StringSplitOptions.None)[0].Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        headers.Should().NotContain(h => h.StartsWith("Bcc:", StringComparison.OrdinalIgnoreCase));
        headers.Should().Contain(h => h.StartsWith("Subject: Hello", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Deliver_throws_when_the_server_is_unreachable_unlike_send()
    {
        var sender = Create(1);
        await FluentActions.Awaiting(() => sender.DeliverAsync("to@example.test", "s", "b")).Should().ThrowAsync<Exception>();
        await FluentActions.Awaiting(() => sender.SendAsync("to@example.test", "s", "b")).Should().NotThrowAsync();
    }

    [Fact]
    public async Task Deliver_throws_for_a_malformed_recipient()
        => await FluentActions.Awaiting(() => Create(1).DeliverAsync("not an address", "s", "b")).Should().ThrowAsync<FormatException>();
}

public class SendEmailFunctionTests
{
    private static ServiceBusReceivedMessage Message(string body) => ServiceBusModelFactory.ServiceBusReceivedMessage(body: BinaryData.FromString(body), messageId: "m-1");
    private static string ValidBody(string to = "to@example.test") => EmailMessageSerializer.ToBody(new EmailMessage(to, "Subject", "<p>Body</p>")).ToString();

    private static SendEmailFunction Create(int port) => new(
        new SmtpEmailSender(Options.Create(new SmtpOptions { Host = "127.0.0.1", Port = port, EnableSsl = false, FromAddress = "from@example.test", TimeoutSeconds = 5 }), NullLogger<SmtpEmailSender>.Instance),
        NullLogger<SendEmailFunction>.Instance);

    [Fact]
    public async Task A_valid_message_is_sent_and_left_for_the_queue_to_complete()
    {
        using var server = new FakeSmtpServer();
        var actions = new Mock<ServiceBusMessageActions>();

        await Create(server.Port).Run(Message(ValidBody()), actions.Object, CancellationToken.None);

        server.Messages.Should().ContainSingle();
        actions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task A_message_that_is_not_an_email_goes_straight_to_the_dead_letter_queue()
    {
        var actions = new Mock<ServiceBusMessageActions>();
        var message = Message("garbage");

        await Create(1).Run(message, actions.Object, CancellationToken.None);

        actions.Verify(a => a.DeadLetterMessageAsync(message, null, "InvalidMessage", It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task A_malformed_recipient_is_dead_lettered_not_retried()
    {
        var actions = new Mock<ServiceBusMessageActions>();
        var message = Message(ValidBody("not an address"));

        await Create(1).Run(message, actions.Object, CancellationToken.None);

        actions.Verify(a => a.DeadLetterMessageAsync(message, null, "InvalidRecipient", It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task An_smtp_outage_escapes_so_service_bus_retries_the_message()
    {
        var actions = new Mock<ServiceBusMessageActions>();
        await FluentActions.Awaiting(() => Create(1).Run(Message(ValidBody()), actions.Object, CancellationToken.None)).Should().ThrowAsync<Exception>();
        actions.VerifyNoOtherCalls(); // not dead-lettered by us: the queue's own delivery count decides when to give up
    }
}
