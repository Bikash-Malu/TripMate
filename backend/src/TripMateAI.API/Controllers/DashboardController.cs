using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Controllers;

/// <summary>Aggregates are always computed for the authenticated caller only.</summary>
[Authorize]
[Route("api/dashboard")]
public class DashboardController : BaseController
{
    private readonly IDashboardService _dashboard;

    public DashboardController(IDashboardService dashboard, ICurrentUser user)
        : base(user)
    {
        _dashboard = dashboard;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<DashboardSummaryDto>>> Summary(CancellationToken ct)
        => Ok(ApiResponse<DashboardSummaryDto>.Ok(await _dashboard.GetSummaryAsync(CurrentUserId, ct)));

    [HttpGet("statistics")]
    public async Task<ActionResult<ApiResponse<DashboardStatisticsDto>>> Statistics(CancellationToken ct)
        => Ok(ApiResponse<DashboardStatisticsDto>.Ok(await _dashboard.GetStatisticsAsync(CurrentUserId, ct)));

    [HttpGet("recent-activity")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RecentActivityDto>>>> RecentActivity([FromQuery] int take = 10, CancellationToken ct = default)
        => Ok(ApiResponse<IReadOnlyList<RecentActivityDto>>.Ok(await _dashboard.GetRecentActivityAsync(CurrentUserId, take, ct)));
}
