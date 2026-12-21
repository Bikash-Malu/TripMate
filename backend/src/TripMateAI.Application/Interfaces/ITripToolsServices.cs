using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Interfaces;

public interface IDocumentService
{
    Task<DocumentsDto> ListAsync(Guid userId, Guid tripId, CancellationToken ct);
    /// <summary>The stream is read at most <see cref="Domain.Entities.TripDocument.MaxBytes"/> + 1 bytes, whatever its declared length.</summary>
    Task<DocumentsDto> UploadAsync(Guid userId, Guid tripId, string fileName, string category, Stream content, CancellationToken ct);
    Task<DocumentDownload> DownloadAsync(Guid userId, Guid tripId, Guid documentId, CancellationToken ct);
    Task<DocumentsDto> DeleteAsync(Guid userId, Guid tripId, Guid documentId, CancellationToken ct);
}

public interface ITripInsightsService
{
    Task<TripAnalyticsDto> GetAnalyticsAsync(Guid userId, Guid tripId, CancellationToken ct);
}

/// <summary>What the model is told about a trip. Contains no names, emails or other account data.</summary>
public sealed record AssistantTripContext(string Text);

public interface ITripAssistant
{
    /// <exception cref="Domain.Exceptions.FeatureNotConfiguredException">No API key.</exception>
    /// <exception cref="Domain.Exceptions.ExternalServiceException">Provider failure.</exception>
    Task<string> AskAsync(AssistantTripContext context, IReadOnlyList<AssistantTurnDto> history, string message, CancellationToken ct);
}

public interface IAssistantService
{
    Task<AssistantReplyDto> AskAsync(Guid userId, Guid tripId, AssistantRequest request, CancellationToken ct);
}
