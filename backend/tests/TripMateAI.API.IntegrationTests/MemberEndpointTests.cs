using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;

namespace TripMateAI.API.IntegrationTests;

public class MemberEndpointTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static int _n;
    private sealed record Account(HttpClient Client, Guid Id, string Email);

    private async Task<Account> NewUserAsync(string first = "Mem")
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var email = $"members{Interlocked.Increment(ref _n)}@example.com";
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "Passw0rd!OK", firstName = first, lastName = "Tester" });
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data.GetProperty("accessToken").GetString());
        return new(client, data.GetProperty("user").GetProperty("id").GetGuid(), email);
    }

    private static async Task<JsonElement> Data(HttpResponseMessage r, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await r.Content.ReadAsStringAsync();
        r.StatusCode.Should().Be(expected, body);
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    private static async Task<string> CreateTripAsync(Account owner)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var res = await owner.Client.PostAsJsonAsync("/api/trips", new
        {
            name = "Goa", destination = "Goa, India", startDate = today.AddDays(30), endDate = today.AddDays(34),
            groupType = "Friends", budget = 1000, currency = "INR", description = (string?)null,
        });
        return (await Data(res, HttpStatusCode.Created)).GetProperty("id").GetString()!;
    }

    private static Task<HttpResponseMessage> Invite(Account by, string trip, string email, string role = "NormalUser")
        => by.Client.PostAsJsonAsync($"/api/trips/{trip}/invitations", new { email, role });

    /// <summary>The raw token only exists in the emailed link.</summary>
    private string LastTokenFor(string email)
    {
        var mail = factory.Emails.Sent.Last(m => m.To.Equals(email, StringComparison.OrdinalIgnoreCase));
        return WebUtility.UrlDecode(Regex.Match(mail.Body, "token=([^\"]+)\"").Groups[1].Value);
    }

    private static Task<HttpResponseMessage> Accept(Account a, string token) => a.Client.PostAsJsonAsync("/api/invitations/accept", new { token });
    private static string[] Roles(JsonElement members) => members.GetProperty("members").EnumerateArray().Select(m => m.GetProperty("role").GetString()!).ToArray();

    [Theory]
    [InlineData("GET", "/api/trips/00000000-0000-0000-0000-000000000001/members")]
    [InlineData("POST", "/api/trips/00000000-0000-0000-0000-000000000001/invitations")]
    [InlineData("POST", "/api/invitations/accept")]
    [InlineData("POST", "/api/invitations/preview")]
    public async Task Requires_authentication(string method, string url)
    {
        var content = method == "POST" ? JsonContent.Create(new { }) : null;
        var res = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = content });
        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Invite_then_accept_adds_the_member_and_emails_a_link()
    {
        var owner = await NewUserAsync("Olive");
        var guest = await NewUserAsync("Gus");
        var trip = await CreateTripAsync(owner);

        var list = await Data(await Invite(owner, trip, guest.Email.ToUpperInvariant()));
        list.GetProperty("invitations").EnumerateArray().Should().ContainSingle();
        var mail = factory.Emails.Sent.Last(m => m.To.Equals(guest.Email, StringComparison.OrdinalIgnoreCase));
        mail.Subject.Should().Contain("Olive Tester").And.Contain("Goa");
        mail.Body.Should().Contain("/invitations/accept?token=");

        var token = LastTokenFor(guest.Email);
        var preview = await Data(await guest.Client.PostAsJsonAsync("/api/invitations/preview", new { token }));
        (preview.GetProperty("state").GetString(), preview.GetProperty("matchesYourAccount").GetBoolean(), preview.GetProperty("invitedByName").GetString())
            .Should().Be(("Pending", true, "Olive Tester"));

        var accepted = await Data(await Accept(guest, token));
        accepted.GetProperty("tripId").GetString().Should().Be(trip);

        var members = await Data(await guest.Client.GetAsync($"/api/trips/{trip}/members"));
        Roles(members).Should().Equal("TripManager", "NormalUser");
        members.GetProperty("canManage").GetBoolean().Should().BeFalse();
        members.GetProperty("invitations").EnumerateArray().Should().BeEmpty(); // pending invitations are for managers only

        (await Accept(guest, token)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity); // a link works once
        var detail = await Data(await guest.Client.GetAsync($"/api/trips/{trip}"));
        detail.GetProperty("activity").EnumerateArray().Select(a => a.GetProperty("type").GetString()).Should().Contain(["member_invited", "member_joined"]);
    }

    [Fact]
    public async Task Only_the_addressed_account_can_accept()
    {
        var owner = await NewUserAsync();
        var guest = await NewUserAsync();
        var other = await NewUserAsync();
        var trip = await CreateTripAsync(owner);
        await Invite(owner, trip, guest.Email);
        var token = LastTokenFor(guest.Email);

        (await Accept(other, token)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await other.Client.GetAsync($"/api/trips/{trip}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var preview = await Data(await other.Client.PostAsJsonAsync("/api/invitations/preview", new { token }));
        preview.GetProperty("matchesYourAccount").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Unknown_token_is_404()
    {
        var a = await NewUserAsync();
        (await Accept(a, "nonsense")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Inviting_again_replaces_the_link_instead_of_duplicating()
    {
        var owner = await NewUserAsync();
        var guest = await NewUserAsync();
        var trip = await CreateTripAsync(owner);
        await Invite(owner, trip, guest.Email);
        var first = LastTokenFor(guest.Email);
        var list = await Data(await Invite(owner, trip, guest.Email, "TripManager"));
        list.GetProperty("invitations").EnumerateArray().Should().ContainSingle().Which.GetProperty("role").GetString().Should().Be("TripManager");
        var second = LastTokenFor(guest.Email);

        second.Should().NotBe(first);
        (await Accept(guest, first)).StatusCode.Should().Be(HttpStatusCode.NotFound); // the old link is dead
        (await Accept(guest, second)).StatusCode.Should().Be(HttpStatusCode.OK);
        Roles(await Data(await owner.Client.GetAsync($"/api/trips/{trip}/members"))).Should().Equal("TripManager", "TripManager");
    }

    [Fact]
    public async Task Cannot_invite_an_existing_member_or_with_a_bad_email()
    {
        var owner = await NewUserAsync();
        var trip = await CreateTripAsync(owner);
        (await Invite(owner, trip, owner.Email)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Invite(owner, trip, "not-an-email")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Revoked_invitations_stop_working()
    {
        var owner = await NewUserAsync();
        var guest = await NewUserAsync();
        var trip = await CreateTripAsync(owner);
        var list = await Data(await Invite(owner, trip, guest.Email));
        var invitationId = list.GetProperty("invitations")[0].GetProperty("id").GetString();
        var token = LastTokenFor(guest.Email);

        var after = await Data(await owner.Client.DeleteAsync($"/api/trips/{trip}/invitations/{invitationId}"));
        after.GetProperty("invitations").EnumerateArray().Should().BeEmpty();
        (await Accept(guest, token)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await owner.Client.DeleteAsync($"/api/trips/{trip}/invitations/{invitationId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Resend_sends_a_new_working_link()
    {
        var owner = await NewUserAsync();
        var guest = await NewUserAsync();
        var trip = await CreateTripAsync(owner);
        var list = await Data(await Invite(owner, trip, guest.Email));
        var first = LastTokenFor(guest.Email);
        await Data(await owner.Client.PostAsync($"/api/trips/{trip}/invitations/{list.GetProperty("invitations")[0].GetProperty("id").GetString()}/resend", null));
        var second = LastTokenFor(guest.Email);
        second.Should().NotBe(first);
        (await Accept(guest, second)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Declining_closes_the_invitation()
    {
        var owner = await NewUserAsync();
        var guest = await NewUserAsync();
        var trip = await CreateTripAsync(owner);
        await Invite(owner, trip, guest.Email);
        var token = LastTokenFor(guest.Email);
        (await guest.Client.PostAsJsonAsync("/api/invitations/decline", new { token })).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Accept(guest, token)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var preview = await Data(await guest.Client.PostAsJsonAsync("/api/invitations/preview", new { token }));
        preview.GetProperty("state").GetString().Should().Be("Rejected");
        (await Data(await owner.Client.GetAsync($"/api/trips/{trip}/members"))).GetProperty("invitations").EnumerateArray().Should().BeEmpty();
    }

    [Fact]
    public async Task Only_managers_can_invite_change_roles_or_remove_others()
    {
        var owner = await NewUserAsync();
        var member = await NewUserAsync();
        var third = await NewUserAsync();
        var trip = await CreateTripAsync(owner);
        await Invite(owner, trip, member.Email);
        await Accept(member, LastTokenFor(member.Email));

        (await Invite(member, trip, "someone@example.com")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await member.Client.PutAsJsonAsync($"/api/trips/{trip}/members/{owner.Id}", new { role = "NormalUser" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await member.Client.DeleteAsync($"/api/trips/{trip}/members/{owner.Id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        // Strangers learn nothing about the trip.
        (await Invite(third, trip, "someone@example.com")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await third.Client.GetAsync($"/api/trips/{trip}/members")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_trip_always_keeps_a_manager()
    {
        var owner = await NewUserAsync();
        var member = await NewUserAsync();
        var trip = await CreateTripAsync(owner);
        await Invite(owner, trip, member.Email);
        await Accept(member, LastTokenFor(member.Email));

        (await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/members/{owner.Id}", new { role = "NormalUser" })).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await owner.Client.DeleteAsync($"/api/trips/{trip}/members/{owner.Id}")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Promote the other member; now the owner may step down and leave.
        var promoted = await Data(await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/members/{member.Id}", new { role = "TripManager" }));
        Roles(promoted).Should().Equal("TripManager", "TripManager");
        var stepped = await Data(await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/members/{owner.Id}", new { role = "NormalUser" }));
        stepped.GetProperty("canManage").GetBoolean().Should().BeFalse();
        (await owner.Client.DeleteAsync($"/api/trips/{trip}/members/{owner.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await owner.Client.GetAsync($"/api/trips/{trip}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_member_can_leave_and_be_invited_again()
    {
        var owner = await NewUserAsync();
        var member = await NewUserAsync();
        var trip = await CreateTripAsync(owner);
        await Invite(owner, trip, member.Email);
        await Accept(member, LastTokenFor(member.Email));

        (await member.Client.DeleteAsync($"/api/trips/{trip}/members/{member.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await member.Client.GetAsync($"/api/trips/{trip}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        // A removed row is soft-deleted; the unique index must not block joining again.
        await Invite(owner, trip, member.Email);
        (await Accept(member, LastTokenFor(member.Email))).StatusCode.Should().Be(HttpStatusCode.OK);
        Roles(await Data(await owner.Client.GetAsync($"/api/trips/{trip}/members"))).Should().Equal("TripManager", "NormalUser");
    }

    [Fact]
    public async Task A_manager_can_remove_a_member_and_the_member_count_follows()
    {
        var owner = await NewUserAsync();
        var member = await NewUserAsync();
        var trip = await CreateTripAsync(owner);
        await Invite(owner, trip, member.Email);
        await Accept(member, LastTokenFor(member.Email));

        (await owner.Client.DeleteAsync($"/api/trips/{trip}/members/{member.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var detail = await Data(await owner.Client.GetAsync($"/api/trips/{trip}"));
        detail.GetProperty("members").GetArrayLength().Should().Be(1);
        detail.GetProperty("activity").EnumerateArray().Select(a => a.GetProperty("type").GetString()).Should().Contain("member_removed");
        (await owner.Client.DeleteAsync($"/api/trips/{trip}/members/{member.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Members_cannot_change_while_the_trip_is_cancelled()
    {
        var owner = await NewUserAsync();
        var trip = await CreateTripAsync(owner);
        (await owner.Client.PostAsync($"/api/trips/{trip}/cancel", null)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Invite(owner, trip, "late@example.com")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Data(await owner.Client.GetAsync($"/api/trips/{trip}/members"))).GetProperty("canManage").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Invitations_are_rate_limited_per_user()
    {
        using var limited = new TestFactory { InvitePermitPerMinute = 10 };
        var client = limited.CreateClient(new() { HandleCookies = false });
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email = "rl@example.com", password = "Passw0rd!OK", firstName = "R", lastName = "L" });
        var token = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var trip = (await Data(await client.PostAsJsonAsync("/api/trips", new
        {
            name = "T", destination = "D", startDate = today.AddDays(3), endDate = today.AddDays(4), groupType = "Solo", budget = 0, currency = "INR", description = (string?)null,
        }), HttpStatusCode.Created)).GetProperty("id").GetString();

        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 11; i++)
            codes.Add((await client.PostAsJsonAsync($"/api/trips/{trip}/invitations", new { email = $"x{i}@example.com", role = "NormalUser" })).StatusCode);
        codes.Take(10).Should().OnlyContain(c => c == HttpStatusCode.OK);
        codes[10].Should().Be(HttpStatusCode.TooManyRequests);
    }
}
