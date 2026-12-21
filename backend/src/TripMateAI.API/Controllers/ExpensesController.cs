using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.API.Controllers;

/// <summary>A trip's shared expenses. Any member can add; the person who added one, or a manager, can change it (enforced in the service).</summary>
[Authorize]
[Route("api/trips/{tripId:guid}/expenses")]
public class ExpensesController : BaseController
{
    private readonly IExpenseService _expenses;

    public ExpensesController(IExpenseService expenses, ICurrentUser user)
        : base(user)
    {
        _expenses = expenses;
    }

    private static ActionResult<ApiResponse<ExpensesDto>> Done(ExpensesDto dto) => new OkObjectResult(ApiResponse<ExpensesDto>.Ok(dto));

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ExpensesDto>>> List(Guid tripId, CancellationToken ct) => Done(await _expenses.ListAsync(CurrentUserId, tripId, ct));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<ExpensesDto>>> Create(Guid tripId, ExpenseRequest request, CancellationToken ct)
        => Done(await _expenses.CreateAsync(CurrentUserId, tripId, request, ct));

    [HttpPut("{expenseId:guid}")]
    public async Task<ActionResult<ApiResponse<ExpensesDto>>> Update(Guid tripId, Guid expenseId, ExpenseRequest request, CancellationToken ct)
        => Done(await _expenses.UpdateAsync(CurrentUserId, tripId, expenseId, request, ct));

    [HttpDelete("{expenseId:guid}")]
    public async Task<ActionResult<ApiResponse<ExpensesDto>>> Delete(Guid tripId, Guid expenseId, CancellationToken ct)
        => Done(await _expenses.DeleteAsync(CurrentUserId, tripId, expenseId, ct));
}

/// <summary>Balances, a suggested way to settle up, and the settlements already recorded.</summary>
[Authorize]
[Route("api/trips/{tripId:guid}/settlement")]
public class SettlementController : BaseController
{
    private readonly ISettlementService _settlement;

    public SettlementController(ISettlementService settlement, ICurrentUser user)
        : base(user)
    {
        _settlement = settlement;
    }

    private static ActionResult<ApiResponse<SettlementSummaryDto>> Done(SettlementSummaryDto dto) => new OkObjectResult(ApiResponse<SettlementSummaryDto>.Ok(dto));

    [HttpGet]
    public async Task<ActionResult<ApiResponse<SettlementSummaryDto>>> Get(Guid tripId, CancellationToken ct) => Done(await _settlement.GetAsync(CurrentUserId, tripId, ct));

    [HttpPost("payments")]
    public async Task<ActionResult<ApiResponse<SettlementSummaryDto>>> Record(Guid tripId, RecordSettlementRequest request, CancellationToken ct)
        => Done(await _settlement.RecordAsync(CurrentUserId, tripId, request, ct));

    [HttpDelete("payments/{settlementId:guid}")]
    public async Task<ActionResult<ApiResponse<SettlementSummaryDto>>> Void(Guid tripId, Guid settlementId, CancellationToken ct)
        => Done(await _settlement.VoidAsync(CurrentUserId, tripId, settlementId, ct));
}
