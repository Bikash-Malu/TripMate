using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Infrastructure.Persistence.Context;

namespace TripMateAI.API.IntegrationTests;

public class TripEndpointTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static int _n;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private async Task<(HttpClient Client, Guid UserId)> NewUserAsync(string first = "Trip")
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var res = await client.PostAsJsonAsync("/api/auth/register",
            new { email = $"trips{Interlocked.Increment(ref _n)}@example.com", password = "Passw0rd!OK", firstName = first, lastName = "Tester" });
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data.GetProperty("accessToken").GetString());
        return (client, data.GetProperty("user").GetProperty("id").GetGuid());
    }

    private static object Body(string name = "Goa Getaway", string destination = "Goa, India", int startOffset = 30, int length = 5,
        decimal budget = 40000, string currency = "INR")
        => new
        {
            name, destination, startDate = Today.AddDays(startOffset), endDate = Today.AddDays(startOffset + length - 1),
            groupType = "Friends", budget, currency, description = "Beach time",
        };

    private static object GenerateBody(int startOffset, int length, string destination = "Jaipur, India") => new
    {
        destination, startDate = Today.AddDays(startOffset), endDate = Today.AddDays(startOffset + length - 1), budget = 50000, currency = "INR",
        groupType = "Friends", travelers = 2, interests = new[] { "Culture" }, pace = "Moderate", accommodation = "MidRange", notes = (string?)null,
    };

    private static async Task<JsonElement> Data(HttpResponseMessage r, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await r.Content.ReadAsStringAsync();
        r.StatusCode.Should().Be(expected, body);
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    private async Task<Guid> CreateAsync(HttpClient c, object? body = null)
        => (await Data(await c.PostAsJsonAsync("/api/trips", body ?? Body()), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private async Task AddMemberAsync(Guid tripId, Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TripMembers.Add((TripMember)Activator.CreateInstance(typeof(TripMember),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, [tripId, userId, TripRole.NormalUser], null)!);
        await db.SaveChangesAsync();
    }

    private static string[] Actions(JsonElement trip) => trip.GetProperty("availableActions").EnumerateArray().Select(x => x.GetString()!).ToArray();
    private static string[] Names(JsonElement page) => page.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("name").GetString()!).ToArray();

    // ---- access ----

    [Theory]
    [InlineData("GET", "/api/trips")]
    [InlineData("POST", "/api/trips")]
    [InlineData("GET", "/api/trips/00000000-0000-0000-0000-000000000001")]
    [InlineData("PUT", "/api/trips/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/trips/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/trips/00000000-0000-0000-0000-000000000001/cancel")]
    public async Task Requires_authentication(string method, string url)
    {
        var content = method is "POST" or "PUT" ? JsonContent.Create(new { }) : null;
        var res = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = content });
        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ---- create / read ----

    [Fact]
    public async Task Create_makes_the_caller_manager_and_returns_full_details()
    {
        var (c, _) = await NewUserAsync("Asha");
        var t = await Data(await c.PostAsJsonAsync("/api/trips", Body()), HttpStatusCode.Created);

        t.GetProperty("name").GetString().Should().Be("Goa Getaway");
        t.GetProperty("status").GetString().Should().Be("Upcoming");
        t.GetProperty("yourRole").GetString().Should().Be("TripManager");
        t.GetProperty("durationDays").GetInt32().Should().Be(5);
        t.GetProperty("daysUntilStart").GetInt32().Should().Be(30);
        t.GetProperty("totalBudget").GetDecimal().Should().Be(40000);
        t.GetProperty("itinerary").ValueKind.Should().Be(JsonValueKind.Null);
        Actions(t).Should().BeEquivalentTo("edit", "cancel", "delete");

        var member = t.GetProperty("members").EnumerateArray().Single();
        (member.GetProperty("name").GetString(), member.GetProperty("role").GetString(), member.GetProperty("isYou").GetBoolean())
            .Should().Be(("Asha Tester", "TripManager", true));
        t.GetProperty("activity").EnumerateArray().Select(a => a.GetProperty("type").GetString()).Should().Contain("trip_created");
    }

    [Fact]
    public async Task Create_rejects_invalid_input_with_field_errors()
    {
        var (c, _) = await NewUserAsync();
        var res = await c.PostAsJsonAsync("/api/trips", new
        {
            name = "", destination = "x", startDate = Today.AddDays(5), endDate = Today.AddDays(1), groupType = "Friends", budget = -5, currency = "RS",
        });
        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var details = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("error").GetProperty("details");
        details.EnumerateObject().Select(p => p.Name).Should().Contain(["Name", "EndDate", "Budget", "Currency"]);
    }

    [Fact]
    public async Task A_trip_can_be_read_only_by_members_and_non_members_get_404()
    {
        var (owner, _) = await NewUserAsync();
        var (stranger, _) = await NewUserAsync();
        var id = await CreateAsync(owner);
        (await owner.GetAsync($"/api/trips/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await stranger.GetAsync($"/api/trips/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await stranger.GetAsync($"/api/trips/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Normal_users_see_the_trip_with_no_actions_and_cannot_change_it()
    {
        var (owner, _) = await NewUserAsync("Olive");
        var (member, memberId) = await NewUserAsync("Mia");
        var id = await CreateAsync(owner);
        await AddMemberAsync(id, memberId);

        var t = await Data(await member.GetAsync($"/api/trips/{id}"));
        t.GetProperty("yourRole").GetString().Should().Be("NormalUser");
        Actions(t).Should().BeEmpty();
        t.GetProperty("members").EnumerateArray().Select(m => m.GetProperty("role").GetString()).Should().Equal("TripManager", "NormalUser");
        t.GetProperty("members").EnumerateArray().Single(m => m.GetProperty("isYou").GetBoolean()).GetProperty("name").GetString().Should().Be("Mia Tester");

        (await member.PutAsJsonAsync($"/api/trips/{id}", Body())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        foreach (var a in new[] { "cancel", "complete", "archive", "restore" })
            (await member.PostAsync($"/api/trips/{id}/{a}", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await member.DeleteAsync($"/api/trips/{id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await owner.GetAsync($"/api/trips/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ---- list ----

    [Fact]
    public async Task List_returns_only_my_trips_with_role_and_counts()
    {
        var (a, _) = await NewUserAsync();
        var (b, _) = await NewUserAsync();
        await CreateAsync(a, Body("Mine 1"));
        await CreateAsync(b, Body("Theirs"));
        var page = await Data(await a.GetAsync("/api/trips"));
        Names(page).Should().Equal("Mine 1");
        var item = page.GetProperty("items")[0];
        (item.GetProperty("yourRole").GetString(), item.GetProperty("memberCount").GetInt32(), item.GetProperty("hasItinerary").GetBoolean())
            .Should().Be(("TripManager", 1, false));
        page.GetProperty("totalCount").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task List_searches_name_and_destination_ignoring_case()
    {
        var (c, _) = await NewUserAsync();
        await CreateAsync(c, Body("Summer in Lisbon", "Lisbon, Portugal"));
        await CreateAsync(c, Body("Work offsite", "Berlin, Germany"));
        Names(await Data(await c.GetAsync("/api/trips?search=lisbon"))).Should().Equal("Summer in Lisbon");
        Names(await Data(await c.GetAsync("/api/trips?search=BERLIN"))).Should().Equal("Work offsite");
        Names(await Data(await c.GetAsync("/api/trips?search=offsite"))).Should().Equal("Work offsite");
        Names(await Data(await c.GetAsync("/api/trips?search=zzz"))).Should().BeEmpty();
    }

    [Fact]
    public async Task Search_treats_percent_and_underscore_literally()
    {
        var (c, _) = await NewUserAsync();
        await CreateAsync(c, Body("Save 100% fun"));
        await CreateAsync(c, Body("Save 1000 fun"));
        await CreateAsync(c, Body("snake_case trip"));
        await CreateAsync(c, Body("snakeXcase trip"));
        Names(await Data(await c.GetAsync("/api/trips?search=100%25"))).Should().Equal("Save 100% fun");
        Names(await Data(await c.GetAsync("/api/trips?search=snake_case"))).Should().Equal("snake_case trip");
        Names(await Data(await c.GetAsync("/api/trips?search=%25"))).Should().Equal("Save 100% fun");
    }

    [Fact]
    public async Task List_filters_by_effective_status_and_hides_archived_by_default()
    {
        var (c, _) = await NewUserAsync();
        await CreateAsync(c, Body("Future", startOffset: 20));
        await CreateAsync(c, Body("Now", startOffset: -1, length: 4));
        await CreateAsync(c, Body("Past", startOffset: -30, length: 3));
        var cancelled = await CreateAsync(c, Body("Cancelled one", startOffset: 40));
        await c.PostAsync($"/api/trips/{cancelled}/cancel", null);
        var archived = await CreateAsync(c, Body("Archived one", startOffset: -60, length: 2));
        await c.PostAsync($"/api/trips/{archived}/archive", null);

        Names(await Data(await c.GetAsync("/api/trips?pageSize=50"))).Should().BeEquivalentTo("Future", "Now", "Past", "Cancelled one");
        Names(await Data(await c.GetAsync("/api/trips?status=Upcoming"))).Should().Equal("Future");
        Names(await Data(await c.GetAsync("/api/trips?status=Ongoing"))).Should().Equal("Now");
        Names(await Data(await c.GetAsync("/api/trips?status=Completed"))).Should().Equal("Past");
        Names(await Data(await c.GetAsync("/api/trips?status=cancelled"))).Should().Equal("Cancelled one");
        Names(await Data(await c.GetAsync("/api/trips?status=Archived"))).Should().Equal("Archived one");

        // the filter agrees with the status each trip reports
        var all = await Data(await c.GetAsync("/api/trips?pageSize=50"));
        var byName = all.GetProperty("items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("name").GetString()!, i => i.GetProperty("status").GetString());
        byName["Future"].Should().Be("Upcoming");
        byName["Now"].Should().Be("Ongoing");
        byName["Past"].Should().Be("Completed");
        byName["Cancelled one"].Should().Be("Cancelled");
    }

    [Fact]
    public async Task List_sorts_and_pages()
    {
        var (c, _) = await NewUserAsync();
        await CreateAsync(c, Body("Bravo", startOffset: 10, budget: 300));
        await CreateAsync(c, Body("Alpha", startOffset: 30, budget: 100));
        await CreateAsync(c, Body("Charlie", startOffset: 20, budget: 200));

        Names(await Data(await c.GetAsync("/api/trips?sort=name_asc"))).Should().Equal("Alpha", "Bravo", "Charlie");
        Names(await Data(await c.GetAsync("/api/trips?sort=name_desc"))).Should().Equal("Charlie", "Bravo", "Alpha");
        Names(await Data(await c.GetAsync("/api/trips?sort=start_asc"))).Should().Equal("Bravo", "Charlie", "Alpha");
        Names(await Data(await c.GetAsync("/api/trips"))).Should().Equal("Alpha", "Charlie", "Bravo"); // default: latest start first
        Names(await Data(await c.GetAsync("/api/trips?sort=budget_desc"))).Should().Equal("Bravo", "Charlie", "Alpha");
        Names(await Data(await c.GetAsync("/api/trips?sort=created_desc"))).Should().Equal("Charlie", "Alpha", "Bravo");

        var p1 = await Data(await c.GetAsync("/api/trips?sort=name_asc&pageSize=2&page=1"));
        var p2 = await Data(await c.GetAsync("/api/trips?sort=name_asc&pageSize=2&page=2"));
        Names(p1).Should().Equal("Alpha", "Bravo");
        Names(p2).Should().Equal("Charlie");
        (p1.GetProperty("totalCount").GetInt32(), p1.GetProperty("totalPages").GetInt32()).Should().Be((3, 2));
        Names(await Data(await c.GetAsync("/api/trips?pageSize=2&page=9"))).Should().BeEmpty();
    }

    [Theory]
    [InlineData("status=Planning")]
    [InlineData("sort=name;drop")]
    [InlineData("pageSize=500")]
    [InlineData("page=0")]
    public async Task List_rejects_bad_query_parameters(string qs)
    {
        var (c, _) = await NewUserAsync();
        (await c.GetAsync($"/api/trips?{qs}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ---- update ----

    [Fact]
    public async Task Manager_can_update_and_the_change_is_logged_and_shown_on_the_dashboard()
    {
        var (c, _) = await NewUserAsync();
        var id = await CreateAsync(c);
        var t = await Data(await c.PutAsJsonAsync($"/api/trips/{id}", Body("Goa Reloaded", "Panaji, Goa", 45, 7, 55000.5m, "usd")));
        t.GetProperty("name").GetString().Should().Be("Goa Reloaded");
        t.GetProperty("destination").GetString().Should().Be("Panaji, Goa");
        t.GetProperty("currency").GetString().Should().Be("USD");
        t.GetProperty("totalBudget").GetDecimal().Should().Be(55000.5m);
        t.GetProperty("durationDays").GetInt32().Should().Be(7);
        t.GetProperty("activity")[0].GetProperty("type").GetString().Should().Be("trip_updated");

        var recent = await Data(await c.GetAsync("/api/dashboard/recent-activity"));
        recent.EnumerateArray().Select(a => a.GetProperty("type").GetString()).Should().Contain(["trip_updated", "trip_created"]);
    }

    [Fact]
    public async Task Invalid_update_changes_nothing_and_unknown_trip_is_404()
    {
        var (c, _) = await NewUserAsync();
        var id = await CreateAsync(c);
        (await c.PutAsJsonAsync($"/api/trips/{id}", Body("", budget: -1))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Data(await c.GetAsync($"/api/trips/{id}"))).GetProperty("name").GetString().Should().Be("Goa Getaway");
        (await c.PutAsJsonAsync($"/api/trips/{Guid.NewGuid()}", Body())).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_stranger_cannot_update_someone_elses_trip()
    {
        var (owner, _) = await NewUserAsync();
        var (stranger, _) = await NewUserAsync();
        var id = await CreateAsync(owner);
        (await stranger.PutAsJsonAsync($"/api/trips/{id}", Body("Hijacked"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Data(await owner.GetAsync($"/api/trips/{id}"))).GetProperty("name").GetString().Should().Be("Goa Getaway");
    }

    // ---- lifecycle ----

    [Fact]
    public async Task Cancel_archive_restore_follow_the_rules_and_each_step_is_logged()
    {
        var (c, _) = await NewUserAsync();
        var id = await CreateAsync(c, Body(startOffset: 20));

        var cancelled = await Data(await c.PostAsync($"/api/trips/{id}/cancel", null));
        cancelled.GetProperty("status").GetString().Should().Be("Cancelled");
        Actions(cancelled).Should().BeEquivalentTo("archive", "restore", "delete"); // no edit while cancelled
        (await c.PostAsync($"/api/trips/{id}/cancel", null)).StatusCode.Should().Be((HttpStatusCode)422);
        (await c.PutAsJsonAsync($"/api/trips/{id}", Body())).StatusCode.Should().Be((HttpStatusCode)422);

        var archived = await Data(await c.PostAsync($"/api/trips/{id}/archive", null));
        archived.GetProperty("status").GetString().Should().Be("Archived");
        Actions(archived).Should().BeEquivalentTo("restore", "delete");
        Names(await Data(await c.GetAsync("/api/trips"))).Should().BeEmpty();

        var restored = await Data(await c.PostAsync($"/api/trips/{id}/restore", null));
        restored.GetProperty("status").GetString().Should().Be("Upcoming");
        Actions(restored).Should().BeEquivalentTo("edit", "cancel", "delete");
        Names(await Data(await c.GetAsync("/api/trips"))).Should().Equal("Goa Getaway");

        restored.GetProperty("activity").EnumerateArray().Select(a => a.GetProperty("type").GetString())
            .Should().Equal("trip_restored", "trip_archived", "trip_cancelled", "trip_created");
        (await c.PostAsync($"/api/trips/{id}/restore", null)).StatusCode.Should().Be((HttpStatusCode)422);
    }

    [Fact]
    public async Task Complete_is_only_for_trips_that_have_started_and_finished_trips_can_be_archived()
    {
        var (c, _) = await NewUserAsync();
        var future = await CreateAsync(c, Body(startOffset: 20));
        (await c.PostAsync($"/api/trips/{future}/complete", null)).StatusCode.Should().Be((HttpStatusCode)422);
        (await c.PostAsync($"/api/trips/{future}/archive", null)).StatusCode.Should().Be((HttpStatusCode)422);

        var ongoing = await CreateAsync(c, Body(startOffset: -1, length: 5));
        var detail = await Data(await c.GetAsync($"/api/trips/{ongoing}"));
        detail.GetProperty("status").GetString().Should().Be("Ongoing");
        Actions(detail).Should().Contain(["complete", "cancel"]);
        var done = await Data(await c.PostAsync($"/api/trips/{ongoing}/complete", null));
        done.GetProperty("status").GetString().Should().Be("Completed");
        Actions(done).Should().Contain("archive").And.NotContain(["complete", "cancel"]);
        (await Data(await c.PostAsync($"/api/trips/{ongoing}/archive", null))).GetProperty("status").GetString().Should().Be("Archived");
    }

    [Fact]
    public async Task Unknown_status_action_is_not_found()
    {
        var (c, _) = await NewUserAsync();
        var id = await CreateAsync(c);
        (await c.PostAsync($"/api/trips/{id}/explode", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ---- itinerary interplay ----

    [Fact]
    public async Task Moving_the_start_date_re_dates_the_itinerary_and_changing_the_length_flags_it_out_of_sync()
    {
        var (c, _) = await NewUserAsync();
        var gen = await Data(await c.PostAsJsonAsync("/api/planner/generate", GenerateBody(30, 3)), HttpStatusCode.Created);
        var id = gen.GetProperty("tripId").GetGuid();
        gen.GetProperty("outOfSync").GetBoolean().Should().BeFalse();

        // same length, later start
        var moved = await Data(await c.PutAsJsonAsync($"/api/trips/{id}", Body("Jaipur", "Jaipur, India", 60, 3)));
        moved.GetProperty("itinerary").GetProperty("outOfSync").GetBoolean().Should().BeFalse();
        var it = await Data(await c.GetAsync($"/api/trips/{id}/itinerary"));
        it.GetProperty("days").EnumerateArray().Select(d => d.GetProperty("date").GetString())
            .Should().Equal(Enumerable.Range(0, 3).Select(i => Today.AddDays(60 + i).ToString("yyyy-MM-dd")));

        // longer trip
        var longer = await Data(await c.PutAsJsonAsync($"/api/trips/{id}", Body("Jaipur", "Jaipur, India", 60, 5)));
        longer.GetProperty("itinerary").GetProperty("outOfSync").GetBoolean().Should().BeTrue();
        longer.GetProperty("itinerary").GetProperty("dayCount").GetInt32().Should().Be(3);
        (await Data(await c.GetAsync($"/api/trips/{id}/itinerary"))).GetProperty("outOfSync").GetBoolean().Should().BeTrue();

        // regenerating fits the new length and clears the flag
        var regen = await Data(await c.PostAsync($"/api/trips/{id}/itinerary/regenerate", null));
        regen.GetProperty("days").GetArrayLength().Should().Be(5);
        regen.GetProperty("outOfSync").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task List_reports_whether_a_trip_has_an_itinerary()
    {
        var (c, _) = await NewUserAsync();
        await CreateAsync(c, Body("Manual"));
        await Data(await c.PostAsJsonAsync("/api/planner/generate", GenerateBody(10, 2)), HttpStatusCode.Created);
        var items = (await Data(await c.GetAsync("/api/trips?pageSize=50"))).GetProperty("items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("name").GetString()!, i => i.GetProperty("hasItinerary").GetBoolean());
        items["Manual"].Should().BeFalse();
        items.Single(kv => kv.Key != "Manual").Value.Should().BeTrue();
    }

    // ---- delete ----

    [Fact]
    public async Task Delete_removes_the_trip_for_everyone_but_keeps_the_rows_for_history()
    {
        var (owner, _) = await NewUserAsync();
        var (member, memberId) = await NewUserAsync();
        var gen = await Data(await owner.PostAsJsonAsync("/api/planner/generate", GenerateBody(10, 2)), HttpStatusCode.Created);
        var id = gen.GetProperty("tripId").GetGuid();
        await AddMemberAsync(id, memberId);

        (await owner.DeleteAsync($"/api/trips/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await owner.GetAsync($"/api/trips/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await member.GetAsync($"/api/trips/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await owner.GetAsync($"/api/trips/{id}/itinerary")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        Names(await Data(await owner.GetAsync("/api/trips"))).Should().BeEmpty();
        (await Data(await member.GetAsync("/api/dashboard/summary"))).GetProperty("totalTrips").GetInt32().Should().Be(0);
        (await owner.DeleteAsync($"/api/trips/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.Trips.IgnoreQueryFilters().SingleAsync(t => t.Id == id);
        row.IsDeleted.Should().BeTrue();
        row.DeletedAt.Should().NotBeNull();
        (await db.Itineraries.IgnoreQueryFilters().SingleAsync(i => i.TripId == id)).IsDeleted.Should().BeTrue();
        (await db.Set<ItineraryItem>().IgnoreQueryFilters().Where(i => i.IsDeleted).CountAsync()).Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task A_stranger_cannot_delete_someone_elses_trip()
    {
        var (owner, _) = await NewUserAsync();
        var (stranger, _) = await NewUserAsync();
        var id = await CreateAsync(owner);
        (await stranger.DeleteAsync($"/api/trips/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await owner.GetAsync($"/api/trips/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
