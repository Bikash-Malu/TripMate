using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Controllers;

/// <summary>A trip's budget breakdown. Reads need membership; changes need the TripManager role (enforced in the service).</summary>
[Authorize]
[Route("api/trips/{tripId:guid}/budget")]
public class BudgetController : BaseController
{
    private readonly IBudgetService _budget;

    public BudgetController(IBudgetService budget, ICurrentUser user)
        : base(user)
    {
        _budget = budget;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<BudgetDto>>> Get(Guid tripId, CancellationToken ct)
        => Ok(ApiResponse<BudgetDto>.Ok(await _budget.GetAsync(CurrentUserId, tripId, ct)));

    [HttpPut]
    public async Task<ActionResult<ApiResponse<BudgetDto>>> Set(Guid tripId, SetBudgetRequest request, CancellationToken ct)
        => Ok(ApiResponse<BudgetDto>.Ok(await _budget.SetAsync(CurrentUserId, tripId, request, ct)));
}

/// <summary>What each member owes towards the trip and what has been paid.</summary>
[Authorize]
[Route("api/trips/{tripId:guid}/contributions")]
public class ContributionsController : BaseController
{
    private readonly IContributionService _contributions;

    public ContributionsController(IContributionService contributions, ICurrentUser user)
        : base(user)
    {
        _contributions = contributions;
    }

    private static ActionResult<ApiResponse<ContributionsDto>> Done(ContributionsDto dto) => new OkObjectResult(ApiResponse<ContributionsDto>.Ok(dto));

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ContributionsDto>>> List(Guid tripId, CancellationToken ct)
        => Done(await _contributions.ListAsync(CurrentUserId, tripId, ct));

    [HttpPost("split-equally")]
    public async Task<ActionResult<ApiResponse<ContributionsDto>>> SplitEqually(Guid tripId, CancellationToken ct)
        => Done(await _contributions.SplitEquallyAsync(CurrentUserId, tripId, ct));

    [HttpPut("{memberUserId:guid}")]
    public async Task<ActionResult<ApiResponse<ContributionsDto>>> SetTarget(Guid tripId, Guid memberUserId, SetContributionRequest request, CancellationToken ct)
        => Done(await _contributions.SetTargetAsync(CurrentUserId, tripId, memberUserId, request, ct));

    [HttpPost("{memberUserId:guid}/payments")]
    public async Task<ActionResult<ApiResponse<ContributionsDto>>> RecordPayment(Guid tripId, Guid memberUserId, RecordPaymentRequest request, CancellationToken ct)
        => Done(await _contributions.RecordPaymentAsync(CurrentUserId, tripId, memberUserId, request, ct));

    [HttpDelete("{memberUserId:guid}/payments/{paymentId:guid}")]
    public async Task<ActionResult<ApiResponse<ContributionsDto>>> VoidPayment(Guid tripId, Guid memberUserId, Guid paymentId, CancellationToken ct)
        => Done(await _contributions.VoidPaymentAsync(CurrentUserId, tripId, memberUserId, paymentId, ct));
}
