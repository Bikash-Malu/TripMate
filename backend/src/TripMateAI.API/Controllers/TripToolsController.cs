using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TripMateAI.API.Extensions;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;

namespace TripMateAI.API.Controllers;

/// <summary>The multipart form for an upload. One class (not loose parameters) so Swagger can describe it.</summary>
public sealed class UploadDocumentForm
{
    public IFormFile? File { get; init; }
    public string? Category { get; init; }
}

/// <summary>Files shared with a trip. Every member can read and add; the uploader or a manager can remove.</summary>
[Authorize]
[Route("api/trips/{tripId:guid}/documents")]
public class DocumentsController : BaseController
{
    private readonly IDocumentService _documents;

    public DocumentsController(IDocumentService documents, ICurrentUser user)
        : base(user)
    {
        _documents = documents;
    }

    private static ActionResult<ApiResponse<DocumentsDto>> Done(DocumentsDto dto) => new OkObjectResult(ApiResponse<DocumentsDto>.Ok(dto));

    [HttpGet]
    public async Task<ActionResult<ApiResponse<DocumentsDto>>> List(Guid tripId, CancellationToken ct) => Done(await _documents.ListAsync(CurrentUserId, tripId, ct));

    [HttpPost]
    [RequestSizeLimit(TripDocument.MaxBytes + 64 * 1024)] // the file plus the form's own overhead
    public async Task<ActionResult<ApiResponse<DocumentsDto>>> Upload(Guid tripId, [FromForm] UploadDocumentForm form, CancellationToken ct)
    {
        if (form.File is null || form.File.Length == 0)
            return BadRequest(ApiResponse<DocumentsDto>.Fail(new ApiError("validation_error", "Choose a file to upload.")));
        await using var stream = form.File.OpenReadStream();
        return Done(await _documents.UploadAsync(CurrentUserId, tripId, form.File.FileName, form.Category ?? nameof(DocumentCategory.Other), stream, ct));
    }

    [HttpGet("{documentId:guid}/download")]
    public async Task<IActionResult> Download(Guid tripId, Guid documentId, CancellationToken ct)
    {
        var file = await _documents.DownloadAsync(CurrentUserId, tripId, documentId, ct);
        // Always a download, never rendered in the page, and never sniffed into another type.
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpDelete("{documentId:guid}")]
    public async Task<ActionResult<ApiResponse<DocumentsDto>>> Delete(Guid tripId, Guid documentId, CancellationToken ct)
        => Done(await _documents.DeleteAsync(CurrentUserId, tripId, documentId, ct));
}

/// <summary>Read-only views of a trip: spending analytics.</summary>
[Authorize]
[Route("api/trips/{tripId:guid}")]
public class TripInsightsController : BaseController
{
    private readonly ITripInsightsService _insights;

    public TripInsightsController(ITripInsightsService insights, ICurrentUser user)
        : base(user)
    {
        _insights = insights;
    }

    [HttpGet("analytics")]
    public async Task<ActionResult<ApiResponse<TripAnalyticsDto>>> Analytics(Guid tripId, CancellationToken ct)
        => Ok(ApiResponse<TripAnalyticsDto>.Ok(await _insights.GetAnalyticsAsync(CurrentUserId, tripId, ct)));
}

/// <summary>Ask the AI about this trip. Rate limited like the other AI calls.</summary>
[Authorize]
[Route("api/trips/{tripId:guid}/assistant")]
public class AssistantController : BaseController
{
    private readonly IAssistantService _assistant;

    public AssistantController(IAssistantService assistant, ICurrentUser user)
        : base(user)
    {
        _assistant = assistant;
    }

    [HttpPost]
    [EnableRateLimiting(ServiceCollectionExtensions.AiRateLimitPolicy)]
    public async Task<ActionResult<ApiResponse<AssistantReplyDto>>> Ask(Guid tripId, AssistantRequest request, CancellationToken ct)
        => Ok(ApiResponse<AssistantReplyDto>.Ok(await _assistant.AskAsync(CurrentUserId, tripId, request, ct)));
}
