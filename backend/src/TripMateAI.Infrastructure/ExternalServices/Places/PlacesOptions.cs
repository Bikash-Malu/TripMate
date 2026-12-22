namespace TripMateAI.Infrastructure.ExternalServices.Places;

public sealed class PlacesOptions
{
    public const string Section = "Places";
    /// <summary>Photon (OpenStreetMap data): free, no key, built for search-as-you-type.</summary>
    public string SearchUrl { get; set; } = "https://photon.komoot.io/api/";
    /// <summary>Wikipedia: free, no key; most cities and landmarks have a lead picture.</summary>
    public string ImageUrl { get; set; } = "https://en.wikipedia.org/w/api.php";
    /// <summary>Wikimedia asks API users to identify themselves. Keep it generic (no personal details).</summary>
    public string UserAgent { get; set; } = "TripMateAI/1.0";
    public int TimeoutSeconds { get; set; } = 8;
    public int MaxSuggestions { get; set; } = 6;
    public int CacheMinutes { get; set; } = 720;
}
