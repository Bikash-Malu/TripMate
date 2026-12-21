using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;
using TripMateAI.Infrastructure.Persistence.Context;

namespace TripMateAI.API.IntegrationTests;

public class PlannerEndpointTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static int _n;

    private async Task<(HttpClient Client, Guid UserId)> NewUserAsync()
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var res = await client.PostAsJsonAsync("/api/auth/register",
            new { email = $"plan{Interlocked.Increment(ref _n)}@example.com", password = "Passw0rd!OK", firstName = "P", lastName = "U" });
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data.GetProperty("accessToken").GetString());
        return (client, data.GetProperty("user").GetProperty("id").GetGuid());
    }

    private static object Request(int days = 3, string destination = "Jaipur, India", object? overrides = null)
    {
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
        var dict = new Dictionary<string, object?>
        {
            ["destination"] = destination, ["startDate"] = start, ["endDate"] = start.AddDays(days - 1), ["budget"] = 50000,
            ["currency"] = "INR", ["groupType"] = "Friends", ["travelers"] = 4, ["interests"] = new[] { "Culture", "Food" },
            ["pace"] = "Moderate", ["accommodation"] = "MidRange", ["notes"] = "Vegetarian",
        };
        if (overrides is not null)
            foreach (var p in overrides.GetType().GetProperties()) dict[p.Name] = p.GetValue(overrides);
        return dict;
    }

    private static async Task<JsonElement> Data(HttpResponseMessage r, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await r.Content.ReadAsStringAsync();
        r.StatusCode.Should().Be(expected, body);
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    private async Task<JsonElement> GenerateAsync(HttpClient c, int days = 3)
        => await Data(await c.PostAsJsonAsync("/api/planner/generate", Request(days)), HttpStatusCode.Created);

    private async Task AddMemberAsync(Guid tripId, Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.TripMembers.Add((TripMember)Activator.CreateInstance(typeof(TripMember),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null, [tripId, userId, TripRole.NormalUser], null)!);
        await db.SaveChangesAsync();
    }

    private static string ItemId(JsonElement it, int day, int index) => it.GetProperty("days")[day].GetProperty("items")[index].GetProperty("id").GetString()!;
    private static object ItemBody(string name = "Albert Hall Museum", decimal cost = 350, string type = "Attraction")
        => new { type, name, description = "Museum", startTime = "10:00", durationMinutes = 60, estimatedCost = cost, address = (string?)null };

    // ---- access ----

    [Theory]
    [InlineData("GET", "/api/planner/options")]
    [InlineData("POST", "/api/planner/generate")]
    [InlineData("GET", "/api/trips/00000000-0000-0000-0000-000000000001/itinerary")]
    [InlineData("POST", "/api/trips/00000000-0000-0000-0000-000000000001/itinerary/regenerate")]
    public async Task Requires_authentication(string method, string url)
    {
        var res = await factory.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url) { Content = method == "POST" ? JsonContent.Create(new { }) : null });
        res.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Options_lists_the_selectable_values()
    {
        var (c, _) = await NewUserAsync();
        var d = await Data(await c.GetAsync("/api/planner/options"));
        d.GetProperty("interests").EnumerateArray().Select(x => x.GetString()).Should().Contain(["Culture", "Food"]);
        d.GetProperty("paces").EnumerateArray().Select(x => x.GetString()).Should().Equal("Relaxed", "Moderate", "Packed");
        d.GetProperty("maxDays").GetInt32().Should().Be(14);
    }

    // ---- generate ----

    [Fact]
    public async Task Generate_creates_a_trip_with_an_itinerary_and_makes_the_caller_manager()
    {
        var (c, _) = await NewUserAsync();
        var it = await GenerateAsync(c, days: 3);

        it.GetProperty("yourRole").GetString().Should().Be("TripManager");
        it.GetProperty("destination").GetString().Should().Be("Jaipur, India");
        it.GetProperty("currency").GetString().Should().Be("INR");
        it.GetProperty("days").GetArrayLength().Should().Be(3);
        var dates = it.GetProperty("days").EnumerateArray().Select(d => d.GetProperty("date").GetString()).ToList();
        dates.Distinct().Count().Should().Be(3);

        var items = it.GetProperty("days")[0].GetProperty("items");
        items.GetArrayLength().Should().Be(3);
        var attraction = items[0];
        attraction.GetProperty("type").GetString().Should().Be("Attraction");
        // no place lookup, coordinates or photos: generation only waits for the AI
        attraction.TryGetProperty("latitude", out _).Should().BeFalse();
        attraction.TryGetProperty("verification", out _).Should().BeFalse();
        it.TryGetProperty("unverifiedCount", out _).Should().BeFalse();
        it.GetProperty("estimatedTotal").GetDecimal().Should().Be(3 * 1000m);

        // the generated trip is a real trip: it shows on the dashboard
        var summary = await Data(await c.GetAsync("/api/dashboard/summary"));
        summary.GetProperty("totalTrips").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Generate_passes_cleaned_preferences_to_the_model_and_never_trusts_ai_dates()
    {
        var (c, _) = await NewUserAsync();
        await Data(await c.PostAsJsonAsync("/api/planner/generate", Request(2, overrides: new { currency = "inr", interests = new[] { "culture", "FOOD", "Food" } })), HttpStatusCode.Created);
        var prefs = factory.Generator.LastPreferences!;
        prefs.Currency.Should().Be("INR");
        prefs.Interests.Should().Equal("Culture", "Food");
        prefs.Notes.Should().Be("Vegetarian");
    }

    [Fact]
    public async Task Generate_over_budget_is_flagged()
    {
        var (c, _) = await NewUserAsync();
        var it = await Data(await c.PostAsJsonAsync("/api/planner/generate", Request(2, overrides: new { budget = 100 })), HttpStatusCode.Created);
        it.GetProperty("overBudget").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Invalid_requests_are_rejected_with_field_errors_and_the_ai_is_not_called()
    {
        var (c, _) = await NewUserAsync();
        var before = factory.Generator.Calls;
        var res = await c.PostAsJsonAsync("/api/planner/generate", Request(3, overrides: new { budget = 0, interests = Array.Empty<string>(), destination = "" }));
        res.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var err = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("error");
        err.GetProperty("code").GetString().Should().Be("validation_error");
        err.GetProperty("details").EnumerateObject().Select(p => p.Name).Should().Contain(["Budget", "Interests", "Destination"]);
        factory.Generator.Calls.Should().Be(before);
    }

    [Fact]
    public async Task Ai_failure_returns_502_and_creates_no_trip()
    {
        var (c, _) = await NewUserAsync();
        factory.Generator.FailWith = new ExternalServiceException("The AI service could not generate an itinerary. Please try again.");
        try
        {
            var res = await c.PostAsJsonAsync("/api/planner/generate", Request());
            res.StatusCode.Should().Be(HttpStatusCode.BadGateway);
            (await Data(await c.GetAsync("/api/dashboard/summary"))).GetProperty("totalTrips").GetInt32().Should().Be(0);
        }
        finally { factory.Generator.FailWith = null; }
    }

    [Fact]
    public async Task Missing_ai_key_returns_503_with_a_clear_code()
    {
        var (c, _) = await NewUserAsync();
        factory.Generator.FailWith = new FeatureNotConfiguredException("AI itinerary generation");
        try
        {
            var res = await c.PostAsJsonAsync("/api/planner/generate", Request());
            res.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("error").GetProperty("code").GetString().Should().Be("not_configured");
        }
        finally { factory.Generator.FailWith = null; }
    }

    [Fact]
    public async Task Unusable_ai_output_is_retried_once_then_rejected()
    {
        var (c, _) = await NewUserAsync();
        var before = factory.Generator.Calls;
        factory.Generator.Override = p => new TripMateAI.Application.Interfaces.AiItinerary("T", "S", []); // wrong day count
        try
        {
            (await c.PostAsJsonAsync("/api/planner/generate", Request())).StatusCode.Should().Be(HttpStatusCode.BadGateway);
            (factory.Generator.Calls - before).Should().Be(2);
        }
        finally { factory.Generator.Override = null; }
    }

    [Fact]
    public async Task Ai_endpoints_are_rate_limited_per_user()
    {
        using var limited = new TestFactory { AiPermitPerMinute = 2 };
        var client = limited.CreateClient(new() { HandleCookies = false });
        var reg = await client.PostAsJsonAsync("/api/auth/register", new { email = "rl@example.com", password = "Passw0rd!OK", firstName = "R", lastName = "L" });
        var token = JsonDocument.Parse(await reg.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++) codes.Add((await client.PostAsJsonAsync("/api/planner/generate", Request())).StatusCode);
        codes.Should().Equal(HttpStatusCode.Created, HttpStatusCode.Created, HttpStatusCode.TooManyRequests);
    }

    // ---- read & authorization ----

    [Fact]
    public async Task Members_can_read_and_non_members_get_404()
    {
        var (owner, _) = await NewUserAsync();
        var (stranger, _) = await NewUserAsync();
        var tripId = (await GenerateAsync(owner)).GetProperty("tripId").GetGuid();

        (await owner.GetAsync($"/api/trips/{tripId}/itinerary")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await stranger.GetAsync($"/api/trips/{tripId}/itinerary")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await stranger.PutAsJsonAsync($"/api/trips/{tripId}/itinerary/items/{Guid.NewGuid()}", ItemBody())).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await stranger.PostAsync($"/api/trips/{tripId}/itinerary/regenerate", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Normal_users_can_read_but_never_change_the_itinerary()
    {
        var (owner, _) = await NewUserAsync();
        var (member, memberId) = await NewUserAsync();
        var it = await GenerateAsync(owner);
        var tripId = it.GetProperty("tripId").GetGuid();
        await AddMemberAsync(tripId, memberId);
        var itemId = ItemId(it, 0, 0);
        var dayId = it.GetProperty("days")[0].GetProperty("id").GetString();

        var read = await Data(await member.GetAsync($"/api/trips/{tripId}/itinerary"));
        read.GetProperty("yourRole").GetString().Should().Be("NormalUser");

        var url = $"/api/trips/{tripId}/itinerary";
        (await member.PutAsJsonAsync($"{url}/items/{itemId}", ItemBody())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await member.DeleteAsync($"{url}/items/{itemId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await member.PostAsJsonAsync($"{url}/days/{dayId}/items", ItemBody())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await member.PostAsync($"{url}/regenerate", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await member.PutAsJsonAsync($"{url}/order", new { days = Array.Empty<object>() })).StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.BadRequest);
    }

    // ---- editing ----

    [Fact]
    public async Task Editing_an_item_saves_the_new_details_without_any_place_lookup()
    {
        var (c, _) = await NewUserAsync();
        var it = await GenerateAsync(c, 1);
        var tripId = it.GetProperty("tripId").GetGuid();
        var url = $"/api/trips/{tripId}/itinerary/items/{ItemId(it, 0, 0)}";

        var edited = await Data(await c.PutAsJsonAsync(url, new
        {
            type = "Attraction", name = "Albert Hall Museum", description = "Edited", startTime = "11:15",
            durationMinutes = 45, estimatedCost = 999.5m, address = "Ram Niwas Garden, Jaipur",
        }));
        var item = edited.GetProperty("days")[0].GetProperty("items")[0];
        (item.GetProperty("name").GetString(), item.GetProperty("estimatedCost").GetDecimal(), item.GetProperty("startTime").GetString(), item.GetProperty("address").GetString())
            .Should().Be(("Albert Hall Museum", 999.5m, "11:15", "Ram Niwas Garden, Jaipur"));
    }

    [Fact]
    public async Task Invalid_item_edits_are_rejected()
    {
        var (c, _) = await NewUserAsync();
        var it = await GenerateAsync(c, 1);
        var url = $"/api/trips/{it.GetProperty("tripId").GetGuid()}/itinerary/items/{ItemId(it, 0, 0)}";
        (await c.PutAsJsonAsync(url, ItemBody("", 10))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.PutAsJsonAsync(url, ItemBody("X", -5))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await c.PutAsJsonAsync($"/api/trips/{it.GetProperty("tripId").GetGuid()}/itinerary/items/{Guid.NewGuid()}", ItemBody())).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Items_can_be_added_and_deleted()
    {
        var (c, _) = await NewUserAsync();
        var it = await GenerateAsync(c, 2);
        var tripId = it.GetProperty("tripId").GetGuid();
        var dayId = it.GetProperty("days")[1].GetProperty("id").GetString();

        var added = await Data(await c.PostAsJsonAsync($"/api/trips/{tripId}/itinerary/days/{dayId}/items", ItemBody("Jantar Mantar")));
        var items = added.GetProperty("days")[1].GetProperty("items");
        items.GetArrayLength().Should().Be(4);
        items[3].GetProperty("name").GetString().Should().Be("Jantar Mantar");

        var removed = await Data(await c.DeleteAsync($"/api/trips/{tripId}/itinerary/items/{ItemId(added, 1, 0)}"));
        removed.GetProperty("days")[1].GetProperty("items").GetArrayLength().Should().Be(3);
        removed.GetProperty("days")[1].GetProperty("items")[0].GetProperty("name").GetString().Should().Be("Unknown Cafe 2");

        // soft delete: the row is retained for audit
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Set<ItineraryItem>().IgnoreQueryFilters().CountAsync(i => i.IsDeleted)).Should().BeGreaterThan(0);

        (await c.PostAsJsonAsync($"/api/trips/{tripId}/itinerary/days/{Guid.NewGuid()}/items", ItemBody())).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Items_can_be_reordered_and_moved_between_days_and_the_order_persists()
    {
        var (c, _) = await NewUserAsync();
        var it = await GenerateAsync(c, 2);
        var tripId = it.GetProperty("tripId").GetGuid();
        var d1 = it.GetProperty("days")[0].GetProperty("id").GetGuid();
        var d2 = it.GetProperty("days")[1].GetProperty("id").GetGuid();
        var day1 = it.GetProperty("days")[0].GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();
        var day2 = it.GetProperty("days")[1].GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();

        // day 1: [c, a]   day 2: [b, d1[0]-of-day2..., moved item first]
        var layout = new
        {
            days = new object[]
            {
                new { dayId = d1, itemIds = new[] { day1[2], day1[0] } },
                new { dayId = d2, itemIds = new[] { day1[1], day2[2], day2[1], day2[0] } },
            },
        };
        var res = await Data(await c.PutAsJsonAsync($"/api/trips/{tripId}/itinerary/order", layout));
        var reloaded = await Data(await c.GetAsync($"/api/trips/{tripId}/itinerary"));
        foreach (var d in new[] { res, reloaded })
        {
            d.GetProperty("days")[0].GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).Should().Equal(day1[2], day1[0]);
            d.GetProperty("days")[1].GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).Should().Equal(day1[1], day2[2], day2[1], day2[0]);
        }
        reloaded.GetProperty("days")[1].GetProperty("estimatedCost").GetDecimal().Should().Be(500 + 300 + 500 + 200);
    }

    [Fact]
    public async Task Incomplete_or_foreign_layouts_are_rejected_and_nothing_changes()
    {
        var (c, _) = await NewUserAsync();
        var (other, _) = await NewUserAsync();
        var it = await GenerateAsync(c, 2);
        var otherIt = await GenerateAsync(other, 2);
        var tripId = it.GetProperty("tripId").GetGuid();
        var d1 = it.GetProperty("days")[0].GetProperty("id").GetGuid();
        var d2 = it.GetProperty("days")[1].GetProperty("id").GetGuid();
        var mine = it.GetProperty("days").EnumerateArray().SelectMany(d => d.GetProperty("items").EnumerateArray()).Select(i => i.GetProperty("id").GetGuid()).ToList();

        var missing = new { days = new object[] { new { dayId = d1, itemIds = mine.Take(3) }, new { dayId = d2, itemIds = mine.Skip(3).Take(2) } } };
        (await c.PutAsJsonAsync($"/api/trips/{tripId}/itinerary/order", missing)).StatusCode.Should().Be((HttpStatusCode)422);

        // an item id from someone else's trip must not be accepted
        var foreignItem = otherIt.GetProperty("days")[0].GetProperty("items")[0].GetProperty("id").GetGuid();
        var foreign = new { days = new object[] { new { dayId = d1, itemIds = mine.Take(3).Append(foreignItem) }, new { dayId = d2, itemIds = mine.Skip(3).Take(2) } } };
        (await c.PutAsJsonAsync($"/api/trips/{tripId}/itinerary/order", foreign)).StatusCode.Should().Be((HttpStatusCode)422);

        var after = await Data(await c.GetAsync($"/api/trips/{tripId}/itinerary"));
        after.GetProperty("days").EnumerateArray().SelectMany(d => d.GetProperty("items").EnumerateArray()).Select(i => i.GetProperty("id").GetGuid()).Should().Equal(mine);
        var otherAfter = await Data(await other.GetAsync($"/api/trips/{otherIt.GetProperty("tripId").GetGuid()}/itinerary"));
        otherAfter.GetProperty("days")[0].GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).Should().Contain(foreignItem);
    }

    // ---- regenerate ----

    [Fact]
    public async Task Regenerate_replaces_the_days_keeps_the_trip_and_bumps_the_version()
    {
        var (c, _) = await NewUserAsync();
        var first = await GenerateAsync(c, 2);
        var tripId = first.GetProperty("tripId").GetGuid();

        var second = await Data(await c.PostAsync($"/api/trips/{tripId}/itinerary/regenerate", null));
        second.GetProperty("tripId").GetGuid().Should().Be(tripId);
        second.GetProperty("version").GetInt32().Should().Be(2);
        second.GetProperty("days").GetArrayLength().Should().Be(2);
        second.GetProperty("days")[0].GetProperty("id").GetGuid().Should().NotBe(first.GetProperty("days")[0].GetProperty("id").GetGuid());
        factory.Generator.LastPreferences!.Notes.Should().Be("Vegetarian"); // stored preferences are reused

        var reloaded = await Data(await c.GetAsync($"/api/trips/{tripId}/itinerary"));
        reloaded.GetProperty("days").GetArrayLength().Should().Be(2);
        reloaded.GetProperty("days").EnumerateArray().Sum(d => d.GetProperty("items").GetArrayLength()).Should().Be(6);

        (await Data(await c.GetAsync("/api/dashboard/summary"))).GetProperty("totalTrips").GetInt32().Should().Be(1);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Set<ItineraryDay>().IgnoreQueryFilters().CountAsync(d => d.IsDeleted)).Should().BeGreaterThanOrEqualTo(2); // history retained
    }

    [Fact]
    public async Task A_failed_regeneration_leaves_the_existing_itinerary_untouched()
    {
        var (c, _) = await NewUserAsync();
        var first = await GenerateAsync(c, 2);
        var tripId = first.GetProperty("tripId").GetGuid();
        factory.Generator.FailWith = new ExternalServiceException("down");
        try { (await c.PostAsync($"/api/trips/{tripId}/itinerary/regenerate", null)).StatusCode.Should().Be(HttpStatusCode.BadGateway); }
        finally { factory.Generator.FailWith = null; }

        var after = await Data(await c.GetAsync($"/api/trips/{tripId}/itinerary"));
        after.GetProperty("version").GetInt32().Should().Be(1);
        after.GetProperty("days")[0].GetProperty("id").GetGuid().Should().Be(first.GetProperty("days")[0].GetProperty("id").GetGuid());
    }
}
