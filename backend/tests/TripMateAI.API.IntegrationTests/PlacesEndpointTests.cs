using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace TripMateAI.API.IntegrationTests;

public class PlacesEndpointTests(TestFactory factory) : IClassFixture<TestFactory>
{
    private static int _n;

    private async Task<HttpClient> SignedInAsync()
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email = $"places{Interlocked.Increment(ref _n)}@example.com", password = "Passw0rd!OK", firstName = "Pla", lastName = "Tester" });
        var data = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data.GetProperty("accessToken").GetString());
        return client;
    }

    [Theory]
    [InlineData("/api/places/search?q=jaipur")]
    [InlineData("/api/places/image?q=hawa+mahal")]
    public async Task Requires_sign_in(string url)
        => (await factory.CreateClient().GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Search_returns_suggestions()
    {
        var res = await (await SignedInAsync()).GetAsync("/api/places/search?q=jaipur");
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        var list = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        list[0].GetProperty("label").GetString().Should().Be("Jaipur, Rajasthan, India");
    }

    [Theory]
    [InlineData("")]
    [InlineData("%20%20")]
    public async Task Blank_search_is_an_empty_list_and_never_calls_the_source(string q)
    {
        var before = factory.Places.Queries.Count;
        var res = await (await SignedInAsync()).GetAsync($"/api/places/search?q={q}");
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetArrayLength().Should().Be(0);
        factory.Places.Queries.Count.Should().Be(before);
    }

    [Fact]
    public async Task Overlong_search_text_is_refused_quietly()
    {
        var res = await (await SignedInAsync()).GetAsync("/api/places/search?q=" + new string('a', 500));
        res.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Image_returns_the_picture_or_null()
    {
        var client = await SignedInAsync();
        var found = await client.GetAsync("/api/places/image?q=hawa+mahal");
        found.Headers.CacheControl!.Private.Should().BeTrue();
        JsonDocument.Parse(await found.Content.ReadAsStringAsync()).RootElement.GetProperty("data").GetProperty("url").GetString().Should().StartWith("https://upload.wikimedia.org/");

        var none = await client.GetAsync("/api/places/image?q=nothing+here");
        none.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonDocument.Parse(await none.Content.ReadAsStringAsync()).RootElement.GetProperty("data").ValueKind.Should().Be(JsonValueKind.Null);
    }
}
