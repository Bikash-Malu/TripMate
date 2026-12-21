using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Infrastructure.Persistence.Context;

namespace TripMateAI.API.IntegrationTests;

public class DashboardEndpointTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static int _n;

    private async Task<(HttpClient Client, Guid UserId)> NewUserAsync()
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var res = await client.PostAsJsonAsync("/api/auth/register",
            new { email = $"dash{Interlocked.Increment(ref _n)}@example.com", password = "Passw0rd!OK", firstName = "D", lastName = "U" });
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data.GetProperty("accessToken").GetString());
        return (client, data.GetProperty("user").GetProperty("id").GetGuid());
    }

    private async Task AddTripAsync(Guid creator, string name, int startOffsetDays, int lengthDays, decimal budget,
        string currency = "INR", params Guid[] extraMembers)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var trip = Trip.Create(creator, name, "Somewhere", today.AddDays(startOffsetDays),
            today.AddDays(startOffsetDays + lengthDays), GroupType.Friends, budget, currency);
        db.Trips.Add(trip);
        await db.SaveChangesAsync();
        foreach (var userId in extraMembers) db.TripMembers.Add(Member(trip.Id, userId));
        await db.SaveChangesAsync();
    }

    private static TripMember Member(Guid tripId, Guid userId)
        => (TripMember)Activator.CreateInstance(typeof(TripMember), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
            null, [tripId, userId, TripRole.NormalUser], null)!;

    private static async Task<JsonElement> Data(HttpResponseMessage r)
    {
        r.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.GetProperty("data").Clone();
    }

    [Theory]
    [InlineData("/api/dashboard/summary")]
    [InlineData("/api/dashboard/statistics")]
    [InlineData("/api/dashboard/recent-activity")]
    public async Task Requires_authentication(string url)
        => (await factory.CreateClient().GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task New_user_gets_a_well_formed_empty_dashboard()
    {
        var (client, _) = await NewUserAsync();
        var s = await Data(await client.GetAsync("/api/dashboard/summary"));
        s.GetProperty("totalTrips").GetInt32().Should().Be(0);
        s.GetProperty("totalPlannedBudget").GetArrayLength().Should().Be(0);
        var stats = await Data(await client.GetAsync("/api/dashboard/statistics"));
        stats.GetProperty("monthlyTravel").GetArrayLength().Should().Be(12);
        stats.GetProperty("monthlyTravel").EnumerateArray().Should().OnlyContain(p => p.GetProperty("trips").GetInt32() == 0);
        (await Data(await client.GetAsync("/api/dashboard/recent-activity"))).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Summary_counts_statuses_travelers_and_budget_per_currency()
    {
        var (client, me) = await NewUserAsync();
        var (_, friend) = await NewUserAsync();
        await AddTripAsync(me, "Upcoming A", 10, 3, 50000, "INR", friend);
        await AddTripAsync(me, "Upcoming B", 3, 2, 20000);
        await AddTripAsync(me, "Past", -30, 4, 10000);
        await AddTripAsync(me, "Euro trip", 40, 5, 900, "EUR");

        var s = await Data(await client.GetAsync("/api/dashboard/summary"));
        s.GetProperty("totalTrips").GetInt32().Should().Be(4);
        s.GetProperty("upcomingTrips").GetInt32().Should().Be(3);
        s.GetProperty("completedTrips").GetInt32().Should().Be(1);
        s.GetProperty("totalTravelers").GetInt32().Should().Be(2);

        var budgets = s.GetProperty("totalPlannedBudget").EnumerateArray()
            .ToDictionary(x => x.GetProperty("currency").GetString()!, x => x.GetProperty("amount").GetDecimal());
        budgets.Should().BeEquivalentTo(new Dictionary<string, decimal> { ["INR"] = 80000m, ["EUR"] = 900m });

        var upcoming = s.GetProperty("upcomingTravelDates").EnumerateArray().Select(x => x.GetProperty("name").GetString()).ToList();
        upcoming.Should().Equal("Upcoming B", "Upcoming A", "Euro trip"); // soonest first
    }

    [Fact]
    public async Task Dashboard_never_includes_other_users_trips()
    {
        var (clientA, userA) = await NewUserAsync();
        var (clientB, userB) = await NewUserAsync();
        await AddTripAsync(userA, "A private trip", 5, 2, 12345);
        await AddTripAsync(userB, "B private trip", 5, 2, 99999);

        var a = await Data(await clientA.GetAsync("/api/dashboard/summary"));
        a.GetProperty("totalTrips").GetInt32().Should().Be(1);
        a.GetProperty("totalPlannedBudget")[0].GetProperty("amount").GetDecimal().Should().Be(12345m);
        (await clientB.GetStringAsync("/api/dashboard/recent-activity")).Should().NotContain("A private trip");
        (await clientA.GetStringAsync("/api/dashboard/statistics")).Should().NotContain("B private trip");
    }

    [Fact]
    public async Task Statistics_bucket_trips_by_start_month_and_rank_budgets()
    {
        var (client, me) = await NewUserAsync();
        await AddTripAsync(me, "Small", 5, 1, 1000);
        await AddTripAsync(me, "Big", 6, 1, 90000);

        var stats = await Data(await client.GetAsync("/api/dashboard/statistics"));
        stats.GetProperty("monthlyTravel").EnumerateArray().Sum(p => p.GetProperty("trips").GetInt32()).Should().Be(2);
        var names = stats.GetProperty("budgetDistribution").EnumerateArray().Select(x => x.GetProperty("tripName").GetString());
        names.Should().Equal("Big", "Small");
    }
}
