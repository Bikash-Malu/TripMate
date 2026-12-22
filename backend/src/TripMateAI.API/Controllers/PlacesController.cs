using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TripMateAI.API.Extensions;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Controllers;

/// <summary>Place search (destination autocomplete) and place pictures. The browser only talks to us, never to the public sources.</summary>
[Authorize]
[Route("api/places")]
[EnableRateLimiting(ServiceCollectionExtensions.PlacesRateLimitPolicy)]
public class PlacesController : BaseController
{
    private const int MaxQueryLength = 120;
    private readonly IPlaceLookup _places;

    public PlacesController(IPlaceLookup places, ICurrentUser user) : base(user)
    {
        _places = places;
    }

    [HttpGet("search")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PlaceSuggestionDto>>>> Search([FromQuery] string? q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Length > MaxQueryLength) return Ok(ApiResponse<IReadOnlyList<PlaceSuggestionDto>>.Ok([]));
        return Ok(ApiResponse<IReadOnlyList<PlaceSuggestionDto>>.Ok(await _places.SearchAsync(q, ct)));
    }

    /// <summary>`data` is null when no picture is found.</summary>
    [HttpGet("image")]
    public async Task<ActionResult<ApiResponse<PlaceImageDto?>>> Image([FromQuery] string? q, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Length > MaxQueryLength) return Ok(ApiResponse<PlaceImageDto?>.Ok(null));
        Response.Headers.CacheControl = "private, max-age=86400"; // a place's picture rarely changes
        return Ok(ApiResponse<PlaceImageDto?>.Ok(await _places.FindImageAsync(q, ct)));
    }
}
