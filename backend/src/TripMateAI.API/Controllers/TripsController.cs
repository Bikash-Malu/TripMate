using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Controllers;

/// <summary>Trips the caller belongs to. Reads need membership, changes need the TripManager role (enforced in the service).</summary>
[Authorize]
[Route("api/trips")]
public class TripsController : BaseController
{
    private readonly ITripService _trips;

    public TripsController(ITripService trips, ICurrentUser user)
        : base(user)
    {
        _trips = trips;
    }

    private static ActionResult<ApiResponse<TripDetailDto>> Done(TripDetailDto dto) => new OkObjectResult(ApiResponse<TripDetailDto>.Ok(dto));

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<TripSummaryDto>>>> List([FromQuery] TripListQuery query, CancellationToken ct)
        => Ok(ApiResponse<PagedResult<TripSummaryDto>>.Ok(await _trips.ListAsync(CurrentUserId, query, ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<TripDetailDto>>> Create(TripRequest request, CancellationToken ct)
    {
        var trip = await _trips.CreateAsync(CurrentUserId, request, ct);
        return Created($"/api/trips/{trip.Id}", ApiResponse<TripDetailDto>.Ok(trip));
    }

    [HttpGet("{tripId:guid}")]
    public async Task<ActionResult<ApiResponse<TripDetailDto>>> Get(Guid tripId, CancellationToken ct)
        => Done(await _trips.GetAsync(CurrentUserId, tripId, ct));

    [HttpPut("{tripId:guid}")]
    public async Task<ActionResult<ApiResponse<TripDetailDto>>> Update(Guid tripId, TripRequest request, CancellationToken ct)
        => Done(await _trips.UpdateAsync(CurrentUserId, tripId, request, ct));

    [HttpPost("{tripId:guid}/{transition:regex(^(cancel|complete|archive|restore)$)}")]
    public async Task<ActionResult<ApiResponse<TripDetailDto>>> ChangeStatus(Guid tripId, string transition, CancellationToken ct)
        => Done(await _trips.ChangeStatusAsync(CurrentUserId, tripId, transition, ct));

    [HttpDelete("{tripId:guid}")]
    public async Task<IActionResult> Delete(Guid tripId, CancellationToken ct)
    {
        await _trips.DeleteAsync(CurrentUserId, tripId, ct);
        return NoContent();
    }
}
