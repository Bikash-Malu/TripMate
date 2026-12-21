using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;

namespace TripMateAI.API.IntegrationTests;

public class FinanceEndpointTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static int _n;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    private sealed record Account(HttpClient Client, Guid Id, string Email);

    private async Task<Account> NewUserAsync(string first = "Fin")
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var email = $"finance{Interlocked.Increment(ref _n)}@example.com";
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

    private static async Task<string> TripAsync(Account owner, decimal budget = 1000)
    {
        var res = await owner.Client.PostAsJsonAsync("/api/trips", new
        {
            name = "Goa", destination = "Goa", startDate = Today.AddDays(30), endDate = Today.AddDays(34), groupType = "Friends",
            budget, currency = "INR", description = (string?)null,
        });
        return (await Data(res, HttpStatusCode.Created)).GetProperty("id").GetString()!;
    }

    private async Task JoinAsync(Account owner, string trip, Account guest)
    {
        await owner.Client.PostAsJsonAsync($"/api/trips/{trip}/invitations", new { email = guest.Email, role = "NormalUser" });
        var mail = factory.Emails.Sent.Last(m => m.To.Equals(guest.Email, StringComparison.OrdinalIgnoreCase));
        var token = System.Net.WebUtility.UrlDecode(Regex.Match(mail.Body, "token=([^\"]+)\"").Groups[1].Value);
        (await guest.Client.PostAsJsonAsync("/api/invitations/accept", new { token })).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static Task<HttpResponseMessage> Pay(Account by, string trip, Guid member, decimal amount, int daysAgo = 0)
        => by.Client.PostAsJsonAsync($"/api/trips/{trip}/contributions/{member}/payments", new { amount, paidOn = Today.AddDays(-daysAgo), note = "UPI" });

    private static JsonElement Row(JsonElement c, Guid user) => c.GetProperty("members").EnumerateArray().Single(m => m.GetProperty("userId").GetGuid() == user);

    [Theory]
    [InlineData("GET", "/api/trips/00000000-0000-0000-0000-000000000001/budget")]
    [InlineData("PUT", "/api/trips/00000000-0000-0000-0000-000000000001/budget")]
    [InlineData("GET", "/api/trips/00000000-0000-0000-0000-000000000001/contributions")]
    [InlineData("POST", "/api/trips/00000000-0000-0000-0000-000000000001/contributions/split-equally")]
    public async Task Requires_authentication(string method, string url)
    {
        var res = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = method == "PUT" ? JsonContent.Create(new { }) : null });
        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---- budget ----

    [Fact]
    public async Task A_manager_sets_the_breakdown_and_members_can_read_it()
    {
        var owner = await NewUserAsync();
        var guest = await NewUserAsync();
        var trip = await TripAsync(owner, 1000);
        await JoinAsync(owner, trip, guest);

        var b = await Data(await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/budget",
            new { allocations = new[] { new { category = "Food", amount = 250 }, new { category = "Accommodation", amount = 500 } } }));
        b.GetProperty("allocated").GetDecimal().Should().Be(750);
        b.GetProperty("unallocated").GetDecimal().Should().Be(250);
        b.GetProperty("canManage").GetBoolean().Should().BeTrue();
        b.GetProperty("allocations").EnumerateArray().Select(a => a.GetProperty("category").GetString()).Should().Equal("Accommodation", "Food");
        b.GetProperty("allocations")[0].GetProperty("percentOfBudget").GetDecimal().Should().Be(50);

        var seen = await Data(await guest.Client.GetAsync($"/api/trips/{trip}/budget"));
        seen.GetProperty("allocated").GetDecimal().Should().Be(750);
        seen.GetProperty("canManage").GetBoolean().Should().BeFalse();

        // Replacing the set clears what is left out.
        var again = await Data(await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/budget", new { allocations = new[] { new { category = "Food", amount = 100 } } }));
        again.GetProperty("allocations").GetArrayLength().Should().Be(1);
        again.GetProperty("allocated").GetDecimal().Should().Be(100);
    }

    [Fact]
    public async Task The_breakdown_cannot_exceed_the_budget_and_must_be_valid()
    {
        var owner = await NewUserAsync();
        var trip = await TripAsync(owner, 1000);
        (await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/budget",
            new { allocations = new[] { new { category = "Food", amount = 600 }, new { category = "Shopping", amount = 500 } } })).StatusCode
            .Should().Be(HttpStatusCode.UnprocessableEntity);
        (await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/budget",
            new { allocations = new[] { new { category = "Food", amount = 1 }, new { category = "Food", amount = 2 } } })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/budget", new { allocations = new[] { new { category = "Food", amount = 0 } } })).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Only_managers_change_the_budget_and_strangers_get_404()
    {
        var owner = await NewUserAsync();
        var guest = await NewUserAsync();
        var stranger = await NewUserAsync();
        var trip = await TripAsync(owner);
        await JoinAsync(owner, trip, guest);
        var body = new { allocations = new[] { new { category = "Food", amount = 10 } } };
        (await guest.Client.PutAsJsonAsync($"/api/trips/{trip}/budget", body)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await stranger.Client.GetAsync($"/api/trips/{trip}/budget")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await stranger.Client.PutAsJsonAsync($"/api/trips/{trip}/budget", body)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task The_trip_budget_cannot_be_edited_below_what_is_allocated()
    {
        var owner = await NewUserAsync();
        var trip = await TripAsync(owner, 1000);
        await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/budget", new { allocations = new[] { new { category = "Food", amount = 800 } } });
        var edit = (decimal b) => owner.Client.PutAsJsonAsync($"/api/trips/{trip}", new
        {
            name = "Goa", destination = "Goa", startDate = Today.AddDays(30), endDate = Today.AddDays(34), groupType = "Friends", budget = b, currency = "INR", description = (string?)null,
        });
        (await edit(700)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await edit(800)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ---- contributions ----

    [Fact]
    public async Task Splitting_equally_divides_the_budget_to_the_cent()
    {
        var owner = await NewUserAsync();
        var a = await NewUserAsync();
        var b = await NewUserAsync();
        var trip = await TripAsync(owner, 100);
        await JoinAsync(owner, trip, a);
        await JoinAsync(owner, trip, b);

        var c = await Data(await owner.Client.PostAsync($"/api/trips/{trip}/contributions/split-equally", null));
        c.GetProperty("members").EnumerateArray().Select(m => m.GetProperty("target").GetDecimal()).Should().Equal(33.34m, 33.33m, 33.33m);
        c.GetProperty("totalTarget").GetDecimal().Should().Be(100);
        c.GetProperty("totalOutstanding").GetDecimal().Should().Be(100);
        Row(c, owner.Id).GetProperty("status").GetString().Should().Be("Pending");
    }

    [Fact]
    public async Task Members_start_unset_until_a_manager_sets_a_target()
    {
        var owner = await NewUserAsync();
        var guest = await NewUserAsync();
        var trip = await TripAsync(owner);
        await JoinAsync(owner, trip, guest);

        var c = await Data(await guest.Client.GetAsync($"/api/trips/{trip}/contributions"));
        Row(c, guest.Id).GetProperty("status").GetString().Should().Be("NotSet");
        (await Pay(guest, trip, guest.Id, 10)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await guest.Client.PutAsJsonAsync($"/api/trips/{trip}/contributions/{guest.Id}", new { target = 300 })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var set = await Data(await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/contributions/{guest.Id}", new { target = 300 }));
        Row(set, guest.Id).GetProperty("target").GetDecimal().Should().Be(300);
        set.GetProperty("canManage").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Payments_move_the_status_and_cannot_overpay()
    {
        var owner = await NewUserAsync();
        var guest = await NewUserAsync();
        var trip = await TripAsync(owner);
        await JoinAsync(owner, trip, guest);
        await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/contributions/{guest.Id}", new { target = 300 });

        var part = await Data(await Pay(guest, trip, guest.Id, 100));
        var row = Row(part, guest.Id);
        (row.GetProperty("status").GetString(), row.GetProperty("paid").GetDecimal(), row.GetProperty("outstanding").GetDecimal()).Should().Be(("PartiallyPaid", 100m, 200m));
        row.GetProperty("payments")[0].GetProperty("recordedByName").GetString().Should().Be("Fin Tester");

        (await Pay(guest, trip, guest.Id, 200.01m)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var done = await Data(await Pay(guest, trip, guest.Id, 200));
        Row(done, guest.Id).GetProperty("status").GetString().Should().Be("Paid");
        done.GetProperty("totalPaid").GetDecimal().Should().Be(300);
        (await Pay(guest, trip, guest.Id, 1)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Payments_are_validated()
    {
        var owner = await NewUserAsync();
        var trip = await TripAsync(owner);
        await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/contributions/{owner.Id}", new { target = 300 });
        (await Pay(owner, trip, owner.Id, 0)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Pay(owner, trip, owner.Id, -4)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Pay(owner, trip, owner.Id, 10, daysAgo: -5)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity); // dated in the future
        (await Pay(owner, trip, owner.Id, 10, daysAgo: 3)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Members_record_only_their_own_payments_while_managers_can_record_any()
    {
        var owner = await NewUserAsync();
        var a = await NewUserAsync();
        var b = await NewUserAsync();
        var trip = await TripAsync(owner, 300);
        await JoinAsync(owner, trip, a);
        await JoinAsync(owner, trip, b);
        await owner.Client.PostAsync($"/api/trips/{trip}/contributions/split-equally", null);

        (await Pay(a, trip, b.Id, 10)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Pay(owner, trip, b.Id, 10)).StatusCode.Should().Be(HttpStatusCode.OK);
        var c = await Data(await a.Client.GetAsync($"/api/trips/{trip}/contributions")); // everyone sees the shared pot
        Row(c, b.Id).GetProperty("paid").GetDecimal().Should().Be(10);
        Row(c, b.Id).GetProperty("payments")[0].GetProperty("recordedByName").GetString().Should().Be("Fin Tester");
    }

    [Fact]
    public async Task A_payment_can_be_voided_by_its_owner_or_a_manager_only()
    {
        var owner = await NewUserAsync();
        var a = await NewUserAsync();
        var b = await NewUserAsync();
        var trip = await TripAsync(owner, 300);
        await JoinAsync(owner, trip, a);
        await JoinAsync(owner, trip, b);
        await owner.Client.PostAsync($"/api/trips/{trip}/contributions/split-equally", null);
        var paid = await Data(await Pay(a, trip, a.Id, 50));
        var paymentId = Row(paid, a.Id).GetProperty("payments")[0].GetProperty("id").GetString();

        (await b.Client.DeleteAsync($"/api/trips/{trip}/contributions/{a.Id}/payments/{paymentId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var after = await Data(await a.Client.DeleteAsync($"/api/trips/{trip}/contributions/{a.Id}/payments/{paymentId}"));
        Row(after, a.Id).GetProperty("status").GetString().Should().Be("Pending");
        (await owner.Client.DeleteAsync($"/api/trips/{trip}/contributions/{a.Id}/payments/{paymentId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_target_cannot_be_lowered_below_what_was_paid()
    {
        var owner = await NewUserAsync();
        var trip = await TripAsync(owner, 500);
        await owner.Client.PostAsync($"/api/trips/{trip}/contributions/split-equally", null);
        await Pay(owner, trip, owner.Id, 400);
        (await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/contributions/{owner.Id}", new { target = 399 })).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        // Re-splitting a lower budget share is refused for the same reason.
        await owner.Client.PutAsJsonAsync($"/api/trips/{trip}", new
        {
            name = "Goa", destination = "Goa", startDate = Today.AddDays(30), endDate = Today.AddDays(34), groupType = "Friends", budget = 300, currency = "INR", description = (string?)null,
        });
        (await owner.Client.PostAsync($"/api/trips/{trip}/contributions/split-equally", null)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Someone_who_leaves_drops_out_of_the_totals_and_gets_their_record_back_on_return()
    {
        var owner = await NewUserAsync();
        var guest = await NewUserAsync();
        var trip = await TripAsync(owner, 200);
        await JoinAsync(owner, trip, guest);
        await owner.Client.PostAsync($"/api/trips/{trip}/contributions/split-equally", null);
        await Pay(guest, trip, guest.Id, 60);

        (await guest.Client.DeleteAsync($"/api/trips/{trip}/members/{guest.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var gone = await Data(await owner.Client.GetAsync($"/api/trips/{trip}/contributions"));
        gone.GetProperty("members").GetArrayLength().Should().Be(1);
        gone.GetProperty("totalPaid").GetDecimal().Should().Be(0);

        await JoinAsync(owner, trip, guest);
        var back = await Data(await owner.Client.GetAsync($"/api/trips/{trip}/contributions"));
        Row(back, guest.Id).GetProperty("paid").GetDecimal().Should().Be(60);
    }

    [Fact]
    public async Task Nothing_changes_while_the_trip_is_cancelled()
    {
        var owner = await NewUserAsync();
        var trip = await TripAsync(owner, 100);
        await owner.Client.PostAsync($"/api/trips/{trip}/contributions/split-equally", null);
        await owner.Client.PostAsync($"/api/trips/{trip}/cancel", null);
        (await Pay(owner, trip, owner.Id, 10)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await owner.Client.PostAsync($"/api/trips/{trip}/contributions/split-equally", null)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await owner.Client.PutAsJsonAsync($"/api/trips/{trip}/budget", new { allocations = new[] { new { category = "Food", amount = 10 } } })).StatusCode
            .Should().Be(HttpStatusCode.UnprocessableEntity);
        var c = await Data(await owner.Client.GetAsync($"/api/trips/{trip}/contributions"));
        (c.GetProperty("isOpen").GetBoolean(), c.GetProperty("canManage").GetBoolean()).Should().Be((false, false));
    }

    [Fact]
    public async Task Strangers_see_nothing()
    {
        var owner = await NewUserAsync();
        var stranger = await NewUserAsync();
        var trip = await TripAsync(owner);
        (await stranger.Client.GetAsync($"/api/trips/{trip}/contributions")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Pay(stranger, trip, stranger.Id, 5)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task The_dashboard_reports_what_the_caller_still_owes_and_contribution_statuses()
    {
        var owner = await NewUserAsync();
        var guest = await NewUserAsync();
        var trip = await TripAsync(owner, 400);
        await JoinAsync(owner, trip, guest);
        await owner.Client.PostAsync($"/api/trips/{trip}/contributions/split-equally", null);
        await Pay(guest, trip, guest.Id, 50);
        await Pay(owner, trip, owner.Id, 200);

        var summary = await Data(await guest.Client.GetAsync("/api/dashboard/summary"));
        var pending = summary.GetProperty("pendingContributions").EnumerateArray().Single();
        (pending.GetProperty("currency").GetString(), pending.GetProperty("amount").GetDecimal()).Should().Be(("INR", 150m));
        (await Data(await owner.Client.GetAsync("/api/dashboard/summary"))).GetProperty("pendingContributions").GetArrayLength().Should().Be(0);

        var stats = await Data(await guest.Client.GetAsync("/api/dashboard/statistics"));
        stats.GetProperty("paymentStatus").EnumerateArray().ToDictionary(s => s.GetProperty("status").GetString()!, s => s.GetProperty("count").GetInt32())
            .Should().BeEquivalentTo(new Dictionary<string, int> { ["PartiallyPaid"] = 1, ["Paid"] = 1 });
    }
}
