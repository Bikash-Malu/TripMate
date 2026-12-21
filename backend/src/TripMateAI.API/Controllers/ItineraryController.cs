using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TripMateAI.API.Extensions;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Controllers;

/// <summary>Itinerary of a trip. Reads need membership; every change needs the TripManager role (enforced in the service).</summary>
[Authorize]
[Route("api/trips/{tripId:guid}/itinerary")]
public class ItineraryController : BaseController
{
    private readonly IPlannerService _planner;

    public ItineraryController(IPlannerService planner, ICurrentUser user)
        : base(user)
    {
        _planner = planner;
    }

    private static ActionResult<ApiResponse<ItineraryDto>> Done(ItineraryDto dto) => new OkObjectResult(ApiResponse<ItineraryDto>.Ok(dto));

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ItineraryDto>>> Get(Guid tripId, CancellationToken ct)
        => Done(await _planner.GetAsync(CurrentUserId, tripId, ct));

    [HttpPost("regenerate")]
    [EnableRateLimiting(ServiceCollectionExtensions.AiRateLimitPolicy)]
    public async Task<ActionResult<ApiResponse<ItineraryDto>>> Regenerate(Guid tripId, CancellationToken ct)
        => Done(await _planner.RegenerateAsync(CurrentUserId, tripId, ct));

    [HttpPost("days/{dayId:guid}/items")]
    [EnableRateLimiting(ServiceCollectionExtensions.AiRateLimitPolicy)]
    public async Task<ActionResult<ApiResponse<ItineraryDto>>> AddItem(Guid tripId, Guid dayId, ItineraryItemRequest request, CancellationToken ct)
        => Done(await _planner.AddItemAsync(CurrentUserId, tripId, dayId, request, ct));

    [HttpPut("items/{itemId:guid}")]
    public async Task<ActionResult<ApiResponse<ItineraryDto>>> UpdateItem(Guid tripId, Guid itemId, ItineraryItemRequest request, CancellationToken ct)
        => Done(await _planner.UpdateItemAsync(CurrentUserId, tripId, itemId, request, ct));

    [HttpDelete("items/{itemId:guid}")]
    public async Task<ActionResult<ApiResponse<ItineraryDto>>> DeleteItem(Guid tripId, Guid itemId, CancellationToken ct)
        => Done(await _planner.DeleteItemAsync(CurrentUserId, tripId, itemId, ct));

    [HttpPut("order")]
    public async Task<ActionResult<ApiResponse<ItineraryDto>>> Reorder(Guid tripId, ReorderItineraryRequest request, CancellationToken ct)
        => Done(await _planner.ReorderAsync(CurrentUserId, tripId, request, ct));

}
