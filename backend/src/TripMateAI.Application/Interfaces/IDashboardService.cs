using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Interfaces;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(Guid userId, CancellationToken ct);
    Task<DashboardStatisticsDto> GetStatisticsAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<RecentActivityDto>> GetRecentActivityAsync(Guid userId, int take, CancellationToken ct);
}
