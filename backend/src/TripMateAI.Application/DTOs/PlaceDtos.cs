namespace TripMateAI.Application.DTOs;

/// <summary>One place matching what the user typed. <see cref="Label"/> is the text to put in the destination field.</summary>
public sealed record PlaceSuggestionDto(string Name, string Label, string? Country, double Latitude, double Longitude);

/// <summary>A picture for a place, with the page it came from so it can be credited.</summary>
public sealed record PlaceImageDto(string Url, string Title, string? PageUrl);
