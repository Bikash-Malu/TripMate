using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using TripMateAI.Application.Interfaces;
using TripMateAI.Infrastructure.DependencyInjection;
using TripMateAI.Infrastructure.ExternalServices.Email;

namespace TripMateAI.Infrastructure.Tests;

public class SmtpEmailSenderTests
{
    private static IEmailSender Resolve(string? host)
    {
        var settings = new Dictionary<string, string?> { ["ConnectionStrings:DefaultConnection"] = "Server=.;Database=x;Trusted_Connection=True;TrustServerCertificate=True" };
        if (host is not null) settings["Email:Smtp:Host"] = host;
        var services = new ServiceCollection();
        services.AddSingleton(Mock.Of<ICurrentUser>());
        services.AddInfrastructure(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return services.BuildServiceProvider().GetRequiredService<IEmailSender>();
    }

    [Fact] public void Sends_nothing_until_an_smtp_host_is_configured() => Resolve(null).Should().BeOfType<NullEmailSender>();
    [Fact] public void Uses_smtp_when_a_host_is_configured() => Resolve("smtp.example.test").Should().BeOfType<SmtpEmailSender>();

    [Fact]
    public async Task A_delivery_failure_is_swallowed_so_the_request_that_triggered_it_does_not_fail()
    {
        var sender = new SmtpEmailSender(Options.Create(new SmtpOptions { Host = "127.0.0.1", Port = 1, EnableSsl = false, FromAddress = "from@example.test", TimeoutSeconds = 3 }),
            NullLogger<SmtpEmailSender>.Instance);
        await FluentActions.Awaiting(() => sender.SendAsync("to@example.test", "Subject\r\nBcc: x@evil.test", "<p>hi</p>")).Should().NotThrowAsync();
    }

    [Fact]
    public async Task A_malformed_recipient_is_swallowed_too()
    {
        var sender = new SmtpEmailSender(Options.Create(new SmtpOptions { Host = "127.0.0.1", Port = 1, FromAddress = "from@example.test" }), NullLogger<SmtpEmailSender>.Instance);
        await FluentActions.Awaiting(() => sender.SendAsync("not an address", "s", "b")).Should().NotThrowAsync();
    }
}
