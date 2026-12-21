using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;

namespace TripMateAI.API.IntegrationTests;

public class FavoriteNotificationEndpointTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static int _n;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    private sealed record Account(HttpClient Client, Guid Id, string Email);

    private async Task<Account> NewUserAsync(string first = "Fav")
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var email = $"favnotif{Interlocked.Increment(ref _n)}@example.com";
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

    private static async Task<string> TripAsync(Account owner, string name = "Goa", decimal budget = 1000)
        => (await Data(await owner.Client.PostAsJsonAsync("/api/trips", new
        {
            name, destination = "Goa", startDate = Today.AddDays(30), endDate = Today.AddDays(34), groupType = "Friends",
            budget, currency = "INR", description = (string?)null,
        }), HttpStatusCode.Created)).GetProperty("id").GetString()!;

    private async Task JoinAsync(Account owner, string trip, Account guest)
    {
        await owner.Client.PostAsJsonAsync($"/api/trips/{trip}/invitations", new { email = guest.Email, role = "NormalUser" });
        var mail = factory.Emails.Sent.Last(m => m.To.Equals(guest.Email, StringComparison.OrdinalIgnoreCase));
        var token = System.Net.WebUtility.UrlDecode(Regex.Match(mail.Body, "token=([^\"]+)\"").Groups[1].Value);
        (await guest.Client.PostAsJsonAsync("/api/invitations/accept", new { token })).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<JsonElement> Notifs(Account a, bool unreadOnly = false)
        => await Data(await a.Client.GetAsync($"/api/notifications?unreadOnly={unreadOnly}"));
    private static string[] Types(JsonElement list) => list.GetProperty("items").EnumerateArray().Select(n => n.GetProperty("type").GetString()!).ToArray();

    [Theory]
    [InlineData("GET", "/api/favorites")]
    [InlineData("POST", "/api/favorites/destinations")]
    [InlineData("GET", "/api/notifications")]
    [InlineData("GET", "/api/notifications/unread-count")]
    [InlineData("POST", "/api/notifications/read-all")]
    [InlineData("GET", "/api/invitations")]
    public async Task Requires_authentication(string method, string url)
    {
        var res = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = method == "POST" ? JsonContent.Create(new { }) : null });
        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---- favorites ----

    [Fact]
    public async Task Saving_a_destination_is_idempotent_and_case_insensitive()
    {
        var a = await NewUserAsync();
        await Data(await a.Client.PostAsJsonAsync("/api/favorites/destinations", new { name = "Jaipur, India", note = "Pink city" }));
        var again = await Data(await a.Client.PostAsJsonAsync("/api/favorites/destinations", new { name = "  JAIPUR, INDIA " }));
        var d = again.GetProperty("destinations").EnumerateArray().Single();
        (d.GetProperty("name").GetString(), d.GetProperty("note").GetString()).Should().Be(("Jaipur, India", "Pink city"));
        (await a.Client.PostAsJsonAsync("/api/favorites/destinations", new { name = " " })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Favorites_are_private_to_their_owner()
    {
        var a = await NewUserAsync(); var b = await NewUserAsync();
        var list = await Data(await a.Client.PostAsJsonAsync("/api/favorites/destinations", new { name = "Lisbon" }));
        var id = list.GetProperty("destinations")[0].GetProperty("id").GetString();
        (await b.Client.GetAsync("/api/favorites")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Data(await b.Client.GetAsync("/api/favorites"))).GetProperty("destinations").GetArrayLength().Should().Be(0);
        (await b.Client.DeleteAsync($"/api/favorites/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Data(await a.Client.DeleteAsync($"/api/favorites/{id}"))).GetProperty("destinations").GetArrayLength().Should().Be(0);
        // and can be saved again after removal (soft-deleted rows must not block the unique index)
        (await Data(await a.Client.PostAsJsonAsync("/api/favorites/destinations", new { name = "Lisbon" }))).GetProperty("destinations").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task A_trip_can_be_starred_only_by_a_member_and_disappears_when_they_leave()
    {
        var owner = await NewUserAsync(); var guest = await NewUserAsync(); var stranger = await NewUserAsync();
        var trip = await TripAsync(owner);
        await JoinAsync(owner, trip, guest);
        (await stranger.Client.PostAsync($"/api/favorites/trips/{trip}", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var starred = await Data(await guest.Client.PostAsync($"/api/favorites/trips/{trip}", null));
        starred.GetProperty("trips").EnumerateArray().Single().GetProperty("name").GetString().Should().Be("Goa");
        (await Data(await guest.Client.PostAsync($"/api/favorites/trips/{trip}", null))).GetProperty("trips").GetArrayLength().Should().Be(1); // idempotent

        await guest.Client.DeleteAsync($"/api/trips/{trip}/members/{guest.Id}");
        (await Data(await guest.Client.GetAsync("/api/favorites"))).GetProperty("trips").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task The_dashboard_lists_saved_destinations()
    {
        var a = await NewUserAsync();
        await a.Client.PostAsJsonAsync("/api/favorites/destinations", new { name = "Kyoto" });
        var s = await Data(await a.Client.GetAsync("/api/dashboard/summary"));
        s.GetProperty("favoriteDestinations").EnumerateArray().Select(f => f.GetProperty("name").GetString()).Should().Equal("Kyoto");
    }

    // ---- notifications ----

    [Fact]
    public async Task Nobody_is_notified_of_their_own_actions_and_nothing_is_sent_without_a_cause()
    {
        var a = await NewUserAsync();
        await TripAsync(a);
        (await Notifs(a)).GetProperty("totalCount").GetInt32().Should().Be(0);
        (await Data(await a.Client.GetAsync("/api/notifications/unread-count"))).GetProperty("count").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task Joining_a_trip_tells_the_managers_and_removal_tells_the_member()
    {
        var owner = await NewUserAsync("Olive"); var guest = await NewUserAsync("Gus");
        var trip = await TripAsync(owner, "Goa Getaway");
        await JoinAsync(owner, trip, guest);

        var forOwner = await Notifs(owner);
        var joined = forOwner.GetProperty("items")[0];
        joined.GetProperty("type").GetString().Should().Be("member_joined");
        joined.GetProperty("message").GetString().Should().Be("Gus Tester joined \"Goa Getaway\"");
        (joined.GetProperty("tripId").GetString(), joined.GetProperty("tripName").GetString()).Should().Be((trip, "Goa Getaway"));
        forOwner.GetProperty("unreadCount").GetInt32().Should().Be(1);

        await owner.Client.DeleteAsync($"/api/trips/{trip}/members/{guest.Id}");
        var forGuest = await Notifs(guest);
        Types(forGuest).Should().Contain("member_removed").And.Contain("invitation_received");
        forGuest.GetProperty("items").EnumerateArray().Single(n => n.GetProperty("type").GetString() == "member_removed")
            .GetProperty("tripId").ValueKind.Should().Be(JsonValueKind.Null); // no longer theirs to open
    }

    [Fact]
    public async Task Money_events_notify_the_people_they_concern_only()
    {
        var owner = await NewUserAsync("Olive"); var b = await NewUserAsync("Bea"); var c = await NewUserAsync("Cy");
        var trip = await TripAsync(owner, "Goa", 300);
        await JoinAsync(owner, trip, b); await JoinAsync(owner, trip, c);
        foreach (var u in new[] { b, c }) await u.Client.PostAsync("/api/notifications/read-all", null);

        await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/contributions/{b.Id}", new { target = 100 });
        Types(await Notifs(b, unreadOnly: true)).Should().Equal("contribution_set");
        (await Notifs(c, unreadOnly: true)).GetProperty("totalCount").GetInt32().Should().Be(0);

        await owner.Client.PostAsJsonAsync($"/api/trips/{trip}/expenses", new
        {
            title = "Dinner", category = "Food", amount = 90, paidOn = Today, paidById = owner.Id, splitMode = "Equal", participants = new[] { new { userId = owner.Id }, new { userId = b.Id } },
        });
        Types(await Notifs(b, true)).Should().Contain("expense_added");
        (await Notifs(c, true)).GetProperty("totalCount").GetInt32().Should().Be(0); // c is not in the split

        await owner.Client.PostAsJsonAsync($"/api/trips/{trip}/settlement/payments", new { fromUserId = b.Id, toUserId = owner.Id, amount = 10, paidOn = Today });
        Types(await Notifs(b, true)).Should().Contain("settlement_recorded");
    }

    [Fact]
    public async Task Cancelling_a_trip_tells_the_other_members()
    {
        var owner = await NewUserAsync(); var b = await NewUserAsync();
        var trip = await TripAsync(owner, "Goa");
        await JoinAsync(owner, trip, b);
        await b.Client.PostAsync("/api/notifications/read-all", null);
        await owner.Client.PostAsync($"/api/trips/{trip}/cancel", null);
        var n = (await Notifs(b, true)).GetProperty("items").EnumerateArray().Single();
        (n.GetProperty("type").GetString(), n.GetProperty("message").GetString()).Should().Be(("trip_cancelled", "Fav Tester cancelled \"Goa\""));
    }

    [Fact]
    public async Task Notifications_can_be_read_one_at_a_time_all_at_once_and_dismissed()
    {
        var owner = await NewUserAsync(); var b = await NewUserAsync();
        var trip = await TripAsync(owner);
        await JoinAsync(owner, trip, b);
        await owner.Client.PostAsync($"/api/trips/{trip}/cancel", null);
        await owner.Client.PostAsync($"/api/trips/{trip}/restore", null);

        var list = await Notifs(b, true);
        var count = list.GetProperty("unreadCount").GetInt32();
        count.Should().BeGreaterThanOrEqualTo(3); // invitation_received, trip_cancelled, trip_restored
        var first = list.GetProperty("items")[0].GetProperty("id").GetString();

        (await b.Client.PostAsync($"/api/notifications/{first}/read", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Data(await b.Client.GetAsync("/api/notifications/unread-count"))).GetProperty("count").GetInt32().Should().Be(count - 1);
        (await owner.Client.PostAsync($"/api/notifications/{first}/read", null)).StatusCode.Should().Be(HttpStatusCode.NotFound); // someone else's
        (await owner.Client.DeleteAsync($"/api/notifications/{first}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        (await b.Client.PostAsync("/api/notifications/read-all", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Notifs(b, true)).GetProperty("totalCount").GetInt32().Should().Be(0);
        (await b.Client.DeleteAsync($"/api/notifications/{first}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Notifs(b)).GetProperty("totalCount").GetInt32().Should().Be(count - 1);
    }

    [Fact]
    public async Task The_list_is_paged_newest_first_and_validated()
    {
        var owner = await NewUserAsync(); var b = await NewUserAsync();
        var trip = await TripAsync(owner);
        await JoinAsync(owner, trip, b);
        await owner.Client.PostAsync($"/api/trips/{trip}/cancel", null);
        await owner.Client.PostAsync($"/api/trips/{trip}/restore", null);
        var page1 = await Data(await b.Client.GetAsync("/api/notifications?pageSize=2"));
        page1.GetProperty("items").GetArrayLength().Should().Be(2);
        page1.GetProperty("items")[0].GetProperty("type").GetString().Should().Be("trip_restored");
        (await Data(await b.Client.GetAsync("/api/notifications?pageSize=2&page=2"))).GetProperty("items").GetArrayLength().Should().BeGreaterThan(0);
        (await b.Client.GetAsync("/api/notifications?pageSize=500")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ---- invitations inside the app ----

    [Fact]
    public async Task An_invitee_with_an_account_sees_the_invitation_in_the_app_and_can_accept_it_without_the_email()
    {
        var owner = await NewUserAsync("Olive"); var guest = await NewUserAsync("Gus");
        var trip = await TripAsync(owner, "Goa Getaway");
        await owner.Client.PostAsJsonAsync($"/api/trips/{trip}/invitations", new { email = guest.Email, role = "TripManager" });

        var mine = await Data(await guest.Client.GetAsync("/api/invitations"));
        var inv = mine.EnumerateArray().Single();
        (inv.GetProperty("tripName").GetString(), inv.GetProperty("invitedByName").GetString(), inv.GetProperty("role").GetString())
            .Should().Be(("Goa Getaway", "Olive Tester", "TripManager"));
        (await Data(await owner.Client.GetAsync("/api/invitations"))).GetArrayLength().Should().Be(0); // addressed to someone else
        Types(await Notifs(guest)).Should().Contain("invitation_received");

        var id = inv.GetProperty("id").GetString();
        (await owner.Client.PostAsync($"/api/invitations/{id}/accept", null)).StatusCode.Should().Be(HttpStatusCode.NotFound); // not theirs
        var accepted = await Data(await guest.Client.PostAsync($"/api/invitations/{id}/accept", null));
        accepted.GetProperty("tripId").GetString().Should().Be(trip);
        (await Data(await guest.Client.GetAsync("/api/invitations"))).GetArrayLength().Should().Be(0);
        (await guest.Client.GetAsync($"/api/trips/{trip}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Declining_in_the_app_tells_the_inviter()
    {
        var owner = await NewUserAsync(); var guest = await NewUserAsync();
        var trip = await TripAsync(owner, "Goa");
        await owner.Client.PostAsJsonAsync($"/api/trips/{trip}/invitations", new { email = guest.Email, role = "NormalUser" });
        var id = (await Data(await guest.Client.GetAsync("/api/invitations"))).EnumerateArray().Single().GetProperty("id").GetString();
        (await guest.Client.PostAsync($"/api/invitations/{id}/decline", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        Types(await Notifs(owner)).Should().Contain("invitation_declined");
        (await guest.Client.PostAsync($"/api/invitations/{id}/accept", null)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
