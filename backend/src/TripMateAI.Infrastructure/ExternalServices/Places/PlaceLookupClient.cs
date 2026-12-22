using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Infrastructure.ExternalServices.Places;

public sealed class PlaceLookupClient : IPlaceLookup
{
    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly PlacesOptions _options;
    private readonly ILogger<PlaceLookupClient> _logger;

    public PlaceLookupClient(HttpClient http, IMemoryCache cache, IOptions<PlacesOptions> options, ILogger<PlaceLookupClient> logger)
    {
        _http = http;
        _cache = cache;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<PlaceSuggestionDto>> SearchAsync(string query, CancellationToken ct)
    {
        var q = Normalize(query);
        if (q.Length < 2) return [];
        return await CachedAsync<IReadOnlyList<PlaceSuggestionDto>>("places:s:" + q, async () =>
        {
            var url = $"{_options.SearchUrl}?q={Uri.EscapeDataString(q)}&limit={_options.MaxSuggestions}&lang=en";
            using var doc = await GetJsonAsync(url, ct);
            if (doc is null) return (Value: [], Cacheable: false);
            if (!doc.RootElement.TryGetProperty("features", out var features)) return (Value: [], Cacheable: true);
            var list = new List<PlaceSuggestionDto>();
            foreach (var f in features.EnumerateArray())
            {
                if (!f.TryGetProperty("properties", out var p) || !f.TryGetProperty("geometry", out var g)) continue;
                var name = Str(p, "name");
                if (name is null || !g.TryGetProperty("coordinates", out var c) || c.GetArrayLength() < 2) continue;
                var country = Str(p, "country");
                // "Jaipur, Rajasthan, India": the place, its region, its country, without repeats.
                var label = string.Join(", ", new[] { name, Str(p, "state"), country }.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase));
                var dto = new PlaceSuggestionDto(name, label, country, c[1].GetDouble(), c[0].GetDouble());
                if (!list.Any(x => x.Label.Equals(dto.Label, StringComparison.OrdinalIgnoreCase))) list.Add(dto);
            }
            return (Value: list, Cacheable: true);
        });
    }

    public async Task<PlaceImageDto?> FindImageAsync(string query, CancellationToken ct)
    {
        var q = Normalize(query);
        if (q.Length < 2) return null;
        return await CachedAsync<PlaceImageDto?>("places:i:" + q, async () =>
        {
            var url = $"{_options.ImageUrl}?action=query&format=json&redirects=1&generator=search&gsrlimit=3&gsrsearch={Uri.EscapeDataString(q)}" +
                      "&prop=pageimages|info&inprop=url&piprop=thumbnail&pithumbsize=800";
            using var doc = await GetJsonAsync(url, ct);
            if (doc is null) return (Value: null, Cacheable: false);
            // No match at all is a real answer ("no picture"), so it is remembered.
            if (!doc.RootElement.TryGetProperty("query", out var qr) || !qr.TryGetProperty("pages", out var pages)) return (Value: null, Cacheable: true);
            // Best search match that actually has a picture.
            foreach (var page in pages.EnumerateObject().Select(x => x.Value).OrderBy(x => x.TryGetProperty("index", out var i) ? i.GetInt32() : int.MaxValue))
            {
                if (!page.TryGetProperty("thumbnail", out var t) || Str(t, "source") is not { } source) continue;
                // Only ever hand the browser an https Wikimedia image address.
                if (!Uri.TryCreate(source, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !uri.Host.EndsWith(".wikimedia.org", StringComparison.OrdinalIgnoreCase)) continue;
                return (Value: new PlaceImageDto(source, Str(page, "title") ?? q, Str(page, "fullurl")), Cacheable: true);
            }
            return (Value: null, Cacheable: true);
        });
    }

    private sealed record Entry<T>(T Value);

    private async Task<T> CachedAsync<T>(string key, Func<Task<(T Value, bool Cacheable)>> load)
    {
        if (_cache.TryGetValue(key, out Entry<T>? hit) && hit is not null) return hit.Value;
        var (value, cacheable) = await load();
        // A failed lookup is not remembered, so the next request tries again.
        if (cacheable) _cache.Set(key, new Entry<T>(value), TimeSpan.FromMinutes(_options.CacheMinutes));
        return value;
    }

    private async Task<JsonDocument?> GetJsonAsync(string url, CancellationToken ct)
    {
        try
        {
            using var response = await _http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Place lookup returned {Status}", (int)response.StatusCode);
                return null;
            }
            return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Place lookup failed");
            return null;
        }
    }

    private static string Normalize(string s) => string.Join(' ', (s ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
    private static string? Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
