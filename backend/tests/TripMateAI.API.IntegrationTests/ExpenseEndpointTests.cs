using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;

namespace TripMateAI.API.IntegrationTests;

public class ExpenseEndpointTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static int _n;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);
    private sealed record Account(HttpClient Client, Guid Id, string Email);

    private async Task<Account> NewUserAsync(string first = "Exp")
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var email = $"expense{Interlocked.Increment(ref _n)}@example.com";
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
        => (await Data(await owner.Client.PostAsJsonAsync("/api/trips", new
        {
            name = "Goa", destination = "Goa", startDate = Today.AddDays(30), endDate = Today.AddDays(34), groupType = "Friends",
            budget, currency = "INR", description = (string?)null,
        }), HttpStatusCode.Created)).GetProperty("id").GetString()!;

    private async Task JoinAsync(Account owner, string trip, Account guest)
    {
        await owner.Client.PostAsJsonAsync($"/api/trips/{trip}/invitations", new { email = guest.Email, role = "NormalUser" });
        var mail = factory.Emails.Sent.Last(m => m.To.Equals(guest.Email, StringComparison.OrdinalIgnoreCase));
        var token = System.Net.WebUtility.UrlDecode(Regex.Match(mail.Body, "token=([^\"]+)\"").Groups[1].Value);
        (await guest.Client.PostAsJsonAsync("/api/invitations/accept", new { token })).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static object Equal(Account payer, decimal amount, string category = "Food", string title = "Dinner", params Account[] people)
        => new { title, category, amount, paidOn = Today, paidById = payer.Id, note = (string?)null, splitMode = "Equal", participants = people.Select(p => new { userId = p.Id }).ToArray() };

    private static Task<HttpResponseMessage> Add(Account by, string trip, object body) => by.Client.PostAsJsonAsync($"/api/trips/{trip}/expenses", body);

    private static JsonElement Balance(JsonElement s, Account a) => s.GetProperty("balances").EnumerateArray().Single(b => b.GetProperty("userId").GetGuid() == a.Id);

    [Theory]
    [InlineData("GET", "/api/trips/00000000-0000-0000-0000-000000000001/expenses")]
    [InlineData("POST", "/api/trips/00000000-0000-0000-0000-000000000001/expenses")]
    [InlineData("GET", "/api/trips/00000000-0000-0000-0000-000000000001/settlement")]
    [InlineData("POST", "/api/trips/00000000-0000-0000-0000-000000000001/settlement/payments")]
    public async Task Requires_authentication(string method, string url)
    {
        var res = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = method == "POST" ? JsonContent.Create(new { }) : null });
        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_expense_is_split_equally_to_the_cent()
    {
        var a = await NewUserAsync("Ann");
        var b = await NewUserAsync("Bob");
        var c = await NewUserAsync("Cat");
        var trip = await TripAsync(a);
        await JoinAsync(a, trip, b); await JoinAsync(a, trip, c);

        var list = await Data(await Add(b, trip, Equal(b, 100, "Food", "Dinner", a, b, c)));
        var e = list.GetProperty("expenses")[0];
        e.GetProperty("shares").EnumerateArray().Select(s => s.GetProperty("amount").GetDecimal()).Should().BeEquivalentTo([33.34m, 33.33m, 33.33m]);
        (e.GetProperty("paidByName").GetString(), e.GetProperty("recordedByName").GetString(), e.GetProperty("canEdit").GetBoolean()).Should().Be(("Bob Tester", "Bob Tester", true));
        list.GetProperty("total").GetDecimal().Should().Be(100);
        list.GetProperty("byCategory").EnumerateArray().Single().GetProperty("spent").GetDecimal().Should().Be(100);
    }

    [Fact]
    public async Task Exact_splits_must_add_up()
    {
        var a = await NewUserAsync(); var b = await NewUserAsync();
        var trip = await TripAsync(a);
        await JoinAsync(a, trip, b);
        object Body(decimal x, decimal y) => new
        {
            title = "Taxi", category = "Transportation", amount = 100, paidOn = Today, paidById = a.Id, note = "airport", splitMode = "Exact",
            participants = new[] { new { userId = a.Id, amount = x }, new { userId = b.Id, amount = y } },
        };
        (await Add(a, trip, Body(70, 20))).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var ok = await Data(await Add(a, trip, Body(70, 30)));
        ok.GetProperty("expenses")[0].GetProperty("shares").EnumerateArray().Select(s => s.GetProperty("amount").GetDecimal()).Should().Equal(70m, 30m);
    }

    [Fact]
    public async Task Expenses_are_validated()
    {
        var a = await NewUserAsync(); var stranger = await NewUserAsync();
        var trip = await TripAsync(a);
        (await Add(a, trip, Equal(a, 0, people: a))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Add(a, trip, Equal(a, 10, title: "", people: a))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Add(a, trip, Equal(a, 10, people: []))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // paid by, or split with, someone who is not on the trip
        (await Add(a, trip, Equal(stranger, 10, people: a))).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Add(a, trip, Equal(a, 10, people: [a, stranger]))).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Add(a, trip, new { title = "x", category = "Food", amount = 10, paidOn = Today.AddDays(5), paidById = a.Id, splitMode = "Equal", participants = new[] { new { userId = a.Id } } }))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Strangers_see_nothing_and_cannot_add()
    {
        var a = await NewUserAsync(); var stranger = await NewUserAsync();
        var trip = await TripAsync(a);
        (await stranger.Client.GetAsync($"/api/trips/{trip}/expenses")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await stranger.Client.GetAsync($"/api/trips/{trip}/settlement")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Add(stranger, trip, Equal(stranger, 10, people: stranger))).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Only_the_recorder_or_a_manager_can_change_an_expense()
    {
        var owner = await NewUserAsync(); var b = await NewUserAsync(); var c = await NewUserAsync();
        var trip = await TripAsync(owner);
        await JoinAsync(owner, trip, b); await JoinAsync(owner, trip, c);
        var id = (await Data(await Add(b, trip, Equal(b, 90, people: [owner, b, c])))).GetProperty("expenses")[0].GetProperty("id").GetString();

        var seenByC = await Data(await c.Client.GetAsync($"/api/trips/{trip}/expenses"));
        seenByC.GetProperty("expenses")[0].GetProperty("canEdit").GetBoolean().Should().BeFalse();
        (await c.Client.DeleteAsync($"/api/trips/{trip}/expenses/{id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await c.Client.PutAsJsonAsync($"/api/trips/{trip}/expenses/{id}", Equal(c, 5, people: c))).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var edited = await Data(await b.Client.PutAsJsonAsync($"/api/trips/{trip}/expenses/{id}", Equal(b, 60, "Food", "Lunch", owner, b)));
        edited.GetProperty("total").GetDecimal().Should().Be(60);
        edited.GetProperty("expenses")[0].GetProperty("shares").GetArrayLength().Should().Be(2);

        var managerView = await Data(await owner.Client.GetAsync($"/api/trips/{trip}/expenses"));
        managerView.GetProperty("expenses")[0].GetProperty("canEdit").GetBoolean().Should().BeTrue();
        var after = await Data(await owner.Client.DeleteAsync($"/api/trips/{trip}/expenses/{id}"));
        after.GetProperty("expenses").GetArrayLength().Should().Be(0);
        (await owner.Client.DeleteAsync($"/api/trips/{trip}/expenses/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Category_totals_sit_next_to_the_budget_allocation()
    {
        var a = await NewUserAsync();
        var trip = await TripAsync(a, 1000);
        await a.Client.PutAsJsonAsync($"/api/trips/{trip}/budget", new { allocations = new[] { new { category = "Food", amount = 300 }, new { category = "Shopping", amount = 100 } } });
        await Add(a, trip, Equal(a, 120, "Food", people: a));
        await Add(a, trip, Equal(a, 80, "Food", "Lunch", a));
        await Add(a, trip, Equal(a, 25, "Tickets", "Fort", a));
        var cats = (await Data(await a.Client.GetAsync($"/api/trips/{trip}/expenses"))).GetProperty("byCategory").EnumerateArray()
            .ToDictionary(c => c.GetProperty("category").GetString()!, c => (c.GetProperty("spent").GetDecimal(), c.GetProperty("allocated").GetDecimal()));
        cats.Should().BeEquivalentTo(new Dictionary<string, (decimal, decimal)> { ["Food"] = (200, 300), ["Shopping"] = (0, 100), ["Tickets"] = (25, 0) });
    }

    // ---- settlement ----

    [Fact]
    public async Task Balances_and_suggested_transfers_settle_everyone()
    {
        var a = await NewUserAsync("Ann"); var b = await NewUserAsync("Bob"); var c = await NewUserAsync("Cat");
        var trip = await TripAsync(a);
        await JoinAsync(a, trip, b); await JoinAsync(a, trip, c);
        await Add(a, trip, Equal(a, 90, "Accommodation", "Hotel", a, b, c));   // Ann paid 90, 30 each
        await Add(b, trip, Equal(b, 30, "Food", "Snacks", b, c));              // Bob paid 30, 15 each

        var s = await Data(await c.Client.GetAsync($"/api/trips/{trip}/settlement"));
        (Balance(s, a).GetProperty("net").GetDecimal(), Balance(s, b).GetProperty("net").GetDecimal(), Balance(s, c).GetProperty("net").GetDecimal())
            .Should().Be((60m, -15m, -45m));
        (Balance(s, c).GetProperty("paid").GetDecimal(), Balance(s, c).GetProperty("owed").GetDecimal(), Balance(s, c).GetProperty("isYou").GetBoolean()).Should().Be((0m, 45m, true));
        s.GetProperty("isSettled").GetBoolean().Should().BeFalse();
        var transfers = s.GetProperty("transfers").EnumerateArray().Select(t => (t.GetProperty("fromName").GetString(), t.GetProperty("toName").GetString(), t.GetProperty("amount").GetDecimal())).ToList();
        transfers.Should().BeEquivalentTo([("Cat Tester", "Ann Tester", 45m), ("Bob Tester", "Ann Tester", 15m)]);
    }

    [Fact]
    public async Task Recording_the_suggested_payments_settles_the_trip()
    {
        var a = await NewUserAsync(); var b = await NewUserAsync();
        var trip = await TripAsync(a);
        await JoinAsync(a, trip, b);
        await Add(a, trip, Equal(a, 100, people: [a, b]));

        object Pay(decimal x) => new { fromUserId = b.Id, toUserId = a.Id, amount = x, paidOn = Today, note = "UPI" };
        var half = await Data(await b.Client.PostAsJsonAsync($"/api/trips/{trip}/settlement/payments", Pay(20)));
        Balance(half, b).GetProperty("net").GetDecimal().Should().Be(-30);
        half.GetProperty("transfers")[0].GetProperty("amount").GetDecimal().Should().Be(30);

        var done = await Data(await a.Client.PostAsJsonAsync($"/api/trips/{trip}/settlement/payments", Pay(30))); // the receiver may record it too
        done.GetProperty("isSettled").GetBoolean().Should().BeTrue();
        done.GetProperty("settlements").GetArrayLength().Should().Be(2);

        var id = done.GetProperty("settlements")[0].GetProperty("id").GetString();
        var voided = await Data(await a.Client.DeleteAsync($"/api/trips/{trip}/settlement/payments/{id}"));
        voided.GetProperty("isSettled").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Settlements_are_validated_and_limited_to_the_people_involved()
    {
        var owner = await NewUserAsync(); var b = await NewUserAsync(); var c = await NewUserAsync();
        var trip = await TripAsync(owner);
        await JoinAsync(owner, trip, b); await JoinAsync(owner, trip, c);
        await Add(owner, trip, Equal(owner, 90, people: [owner, b, c]));
        Task<HttpResponseMessage> Pay(Account by, Account from, Account to, decimal x = 10)
            => by.Client.PostAsJsonAsync($"/api/trips/{trip}/settlement/payments", new { fromUserId = from.Id, toUserId = to.Id, amount = x, paidOn = Today });

        (await Pay(b, b, b)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Pay(b, b, owner, 0)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Pay(b, c, owner)).StatusCode.Should().Be(HttpStatusCode.Forbidden); // b is neither payer nor receiver
        (await Pay(owner, c, owner)).StatusCode.Should().Be(HttpStatusCode.OK);     // a manager may
        var stranger = await NewUserAsync();
        (await Pay(owner, stranger, owner)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Someone_who_left_stays_in_the_balances_until_settled()
    {
        var a = await NewUserAsync("Ann"); var b = await NewUserAsync("Bob");
        var trip = await TripAsync(a);
        await JoinAsync(a, trip, b);
        await Add(a, trip, Equal(a, 100, people: [a, b]));
        (await b.Client.DeleteAsync($"/api/trips/{trip}/members/{b.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var s = await Data(await a.Client.GetAsync($"/api/trips/{trip}/settlement"));
        var bob = Balance(s, b);
        (bob.GetProperty("isMember").GetBoolean(), bob.GetProperty("net").GetDecimal()).Should().Be((false, -50m));
        s.GetProperty("transfers")[0].GetProperty("fromName").GetString().Should().Be("Bob Tester");
        // and cannot be put into a new expense
        (await Add(a, trip, Equal(a, 10, people: [a, b]))).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Nothing_changes_while_the_trip_is_cancelled()
    {
        var a = await NewUserAsync();
        var trip = await TripAsync(a);
        var id = (await Data(await Add(a, trip, Equal(a, 10, people: a)))).GetProperty("expenses")[0].GetProperty("id").GetString();
        await a.Client.PostAsync($"/api/trips/{trip}/cancel", null);
        (await Add(a, trip, Equal(a, 10, people: a))).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await a.Client.DeleteAsync($"/api/trips/{trip}/expenses/{id}")).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var list = await Data(await a.Client.GetAsync($"/api/trips/{trip}/expenses"));
        (list.GetProperty("isOpen").GetBoolean(), list.GetProperty("expenses")[0].GetProperty("canEdit").GetBoolean()).Should().Be((false, false));
    }

    [Fact]
    public async Task The_dashboard_reports_actual_expenses_and_categories()
    {
        var a = await NewUserAsync(); var b = await NewUserAsync();
        var trip = await TripAsync(a);
        await JoinAsync(a, trip, b);
        await Add(a, trip, Equal(a, 120, "Food", people: [a, b]));
        await Add(b, trip, Equal(b, 80, "Tickets", "Fort", a, b));

        var sum = await Data(await b.Client.GetAsync("/api/dashboard/summary"));
        var total = sum.GetProperty("totalActualExpenses").EnumerateArray().Single();
        (total.GetProperty("currency").GetString(), total.GetProperty("amount").GetDecimal()).Should().Be(("INR", 200m));
        var stats = await Data(await b.Client.GetAsync("/api/dashboard/statistics"));
        stats.GetProperty("expenseCategories").EnumerateArray().Select(c => (c.GetProperty("category").GetString(), c.GetProperty("amount").GetDecimal()))
            .Should().Equal(("Food", 120m), ("Tickets", 80m));
    }
}
