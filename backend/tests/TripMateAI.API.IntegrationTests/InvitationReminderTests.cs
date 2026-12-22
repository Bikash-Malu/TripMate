using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.IntegrationTests;

/// <summary>The daily reminder (run by the Azure timer function) uses the same service, database and email sender as the API.</summary>
public class InvitationReminderTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static int _n;

    private async Task<(HttpClient Client, string Email)> NewUserAsync()
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var email = $"reminder{Interlocked.Increment(ref _n)}@example.com";
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "Passw0rd!OK", firstName = "Rem", lastName = "Tester" });
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data.GetProperty("accessToken").GetString());
        return (client, email);
    }

    private static async Task<string> CreateTripAsync(HttpClient owner, string name)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var res = await owner.PostAsJsonAsync("/api/trips", new
        {
            name, destination = "Goa, India", startDate = today.AddDays(30), endDate = today.AddDays(34),
            groupType = "Friends", budget = 1000, currency = "INR", description = (string?)null,
        });
        res.StatusCode.Should().Be(HttpStatusCode.Created);
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("id").GetString()!;
    }

    private async Task<int> RunReminderAsync()
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IInvitationReminderService>().SendRemindersAsync("https://app.example.com/", CancellationToken.None);
    }

    [Fact]
    public async Task Sends_one_email_per_address_listing_every_open_invitation()
    {
        var (owner, _) = await NewUserAsync();
        var invited = $"waiting{Interlocked.Increment(ref _n)}@example.com";
        foreach (var name in new[] { "Goa Beach", "Manali Trek" })
            (await owner.PostAsJsonAsync($"/api/trips/{await CreateTripAsync(owner, name)}/invitations", new { email = invited, role = "NormalUser" })).EnsureSuccessStatusCode();
        var before = factory.Emails.Sent.Count(m => m.To == invited);

        var sent = await RunReminderAsync();

        sent.Should().BeGreaterThanOrEqualTo(1);
        var reminders = factory.Emails.Sent.Where(m => m.To == invited).Skip(before).ToList();
        reminders.Should().ContainSingle();
        reminders[0].Subject.Should().Contain("2 trip invitations");
        reminders[0].Body.Should().Contain("Goa Beach").And.Contain("Manali Trek").And.Contain("https://app.example.com/notifications");
    }

    [Fact]
    public async Task Does_not_remind_once_the_invitation_is_declined()
    {
        var (owner, _) = await NewUserAsync();
        var (guest, guestEmail) = await NewUserAsync();
        var trip = await CreateTripAsync(owner, "Decline Trip");
        (await owner.PostAsJsonAsync($"/api/trips/{trip}/invitations", new { email = guestEmail, role = "NormalUser" })).EnsureSuccessStatusCode();
        var list = JsonDocument.Parse(await (await guest.GetAsync("/api/invitations")).Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        var id = list.EnumerateArray().Single().GetProperty("id").GetString();
        (await guest.PostAsync($"/api/invitations/{id}/decline", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var before = factory.Emails.Sent.Count(m => m.To == guestEmail);

        await RunReminderAsync();

        factory.Emails.Sent.Count(m => m.To == guestEmail).Should().Be(before);
    }
}
