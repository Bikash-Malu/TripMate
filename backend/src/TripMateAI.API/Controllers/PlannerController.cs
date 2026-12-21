using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TripMateAI.API.Extensions;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Controllers;

[Authorize]
[Route("api/planner")]
public class PlannerController : BaseController
{
    private readonly IPlannerService _planner;

    public PlannerController(IPlannerService planner, ICurrentUser user)
        : base(user)
    {
        _planner = planner;
    }

    [HttpGet("options")]
    public ActionResult<ApiResponse<PlannerOptionsDto>> Options() => Ok(ApiResponse<PlannerOptionsDto>.Ok(_planner.GetOptions()));

    /// <summary>Generates an itinerary with AI, verifies its places and creates the trip.</summary>
    [HttpPost("generate")]
    [EnableRateLimiting(ServiceCollectionExtensions.AiRateLimitPolicy)]
    public async Task<ActionResult<ApiResponse<ItineraryDto>>> Generate(GenerateItineraryRequest request, CancellationToken ct)
    {
        var result = await _planner.GenerateAsync(CurrentUserId, request, ct);
        return Created($"/api/trips/{result.TripId}/itinerary", ApiResponse<ItineraryDto>.Ok(result));
    }
}
