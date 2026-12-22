using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TripMateAI.Infrastructure.ExternalServices.Places;

namespace TripMateAI.Infrastructure.Tests;

public class PlaceLookupTests
{
    private static PlaceLookupClient Create(FakeHandler h)
        => new(new HttpClient(h), new MemoryCache(new MemoryCacheOptions()), Options.Create(new PlacesOptions()), NullLogger<PlaceLookupClient>.Instance);

    private const string Photon = """
        {"features":[
          {"geometry":{"coordinates":[75.78,26.91]},"properties":{"name":"Jaipur","state":"Rajasthan","country":"India"}},
          {"geometry":{"coordinates":[75.78,26.91]},"properties":{"name":"Jaipur","state":"Rajasthan","country":"India"}},
          {"geometry":{"coordinates":[1,2]},"properties":{"state":"No name"}},
          {"geometry":{"coordinates":[-3.7,40.4]},"properties":{"name":"Madrid","country":"Madrid"}}
        ]}
        """;

    [Fact]
    public async Task Search_returns_labelled_places_without_duplicates_or_nameless_entries()
    {
        var h = new FakeHandler().Enqueue(HttpStatusCode.OK, Photon);
        var result = await Create(h).SearchAsync("Jaipur", CancellationToken.None);

        result.Select(r => r.Label).Should().Equal("Jaipur, Rajasthan, India", "Madrid");
        result[0].Latitude.Should().Be(26.91);
        result[0].Longitude.Should().Be(75.78);
        h.Calls.Single().Request.RequestUri!.Query.Should().Contain("q=jaipur");
    }

    [Fact]
    public async Task Search_is_cached_and_ignores_very_short_input()
    {
        var h = new FakeHandler().Enqueue(HttpStatusCode.OK, Photon);
        var client = Create(h);

        await client.SearchAsync("Jaipur", CancellationToken.None);
        await client.SearchAsync("  jaipur ", CancellationToken.None);
        (await client.SearchAsync("a", CancellationToken.None)).Should().BeEmpty();

        h.Calls.Should().HaveCount(1);
    }

    [Fact]
    public async Task Search_failure_gives_an_empty_list_and_is_not_remembered()
    {
        var h = new FakeHandler().Enqueue(HttpStatusCode.ServiceUnavailable, "{}").Enqueue(HttpStatusCode.OK, Photon);
        var client = Create(h);

        (await client.SearchAsync("Jaipur", CancellationToken.None)).Should().BeEmpty();
        (await client.SearchAsync("Jaipur", CancellationToken.None)).Should().NotBeEmpty();
    }

    [Fact]
    public async Task Search_network_error_gives_an_empty_list()
    {
        var h = new FakeHandler().EnqueueThrow(new HttpRequestException("down"));
        (await Create(h).SearchAsync("Jaipur", CancellationToken.None)).Should().BeEmpty();
    }

    private const string Wiki = """
        {"query":{"pages":{
          "1":{"title":"Jaipur (disambiguation)","index":1,"fullurl":"https://en.wikipedia.org/wiki/Jaipur_(disambiguation)"},
          "2":{"title":"Hawa Mahal","index":2,"fullurl":"https://en.wikipedia.org/wiki/Hawa_Mahal","thumbnail":{"source":"https://upload.wikimedia.org/x/Hawa.jpg"}}
        }}}
        """;

    [Fact]
    public async Task Image_picks_the_best_match_that_has_a_picture()
    {
        var image = await Create(new FakeHandler().Enqueue(HttpStatusCode.OK, Wiki)).FindImageAsync("Hawa Mahal Jaipur", CancellationToken.None);

        image.Should().NotBeNull();
        image!.Url.Should().Be("https://upload.wikimedia.org/x/Hawa.jpg");
        image.Title.Should().Be("Hawa Mahal");
        image.PageUrl.Should().Be("https://en.wikipedia.org/wiki/Hawa_Mahal");
    }

    [Theory]
    [InlineData("http://upload.wikimedia.org/x.jpg")]
    [InlineData("https://evil.example.com/x.jpg")]
    [InlineData("javascript:alert(1)")]
    public async Task Image_never_returns_an_address_outside_https_wikimedia(string source)
    {
        var body = "{\"query\":{\"pages\":{\"1\":{\"title\":\"T\",\"index\":1,\"thumbnail\":{\"source\":\"" + source + "\"}}}}}";
        (await Create(new FakeHandler().Enqueue(HttpStatusCode.OK, body)).FindImageAsync("Anything", CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task Image_not_found_is_remembered_but_a_failure_is_not()
    {
        var h = new FakeHandler().Enqueue(HttpStatusCode.OK, "{\"batchcomplete\":\"\"}");
        var client = Create(h);
        (await client.FindImageAsync("Nowhere Special", CancellationToken.None)).Should().BeNull();
        (await client.FindImageAsync("Nowhere Special", CancellationToken.None)).Should().BeNull();
        h.Calls.Should().HaveCount(1);

        var failing = new FakeHandler().Enqueue(HttpStatusCode.BadGateway, "{}").Enqueue(HttpStatusCode.OK, Wiki);
        var c2 = Create(failing);
        (await c2.FindImageAsync("Hawa Mahal", CancellationToken.None)).Should().BeNull();
        (await c2.FindImageAsync("Hawa Mahal", CancellationToken.None)).Should().NotBeNull();
    }
}
