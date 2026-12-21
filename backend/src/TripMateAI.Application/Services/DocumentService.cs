using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Entities;
using TripMateAI.Domain.Enums;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

public sealed class DocumentService : IDocumentService
{
    private readonly IAppDbContext _context;
    private readonly IFileStorage _storage;
    private readonly INotifier _notifier;

    public DocumentService(IAppDbContext context, IFileStorage storage, INotifier notifier)
    {
        _context = context;
        _storage = storage;
        _notifier = notifier;
    }

    public async Task<DocumentsDto> ListAsync(Guid userId, Guid tripId, CancellationToken ct)
    {
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, false, "", ct);
        return await BuildAsync(trip, userId, role, ct);
    }

    public async Task<DocumentsDto> UploadAsync(Guid userId, Guid tripId, string fileName, string category, Stream content, CancellationToken ct)
    {
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, false, "", ct);
        if (!trip.CanEdit) throw new DomainException("This trip is closed, so documents can no longer be added.");
        if (!Enum.TryParse<DocumentCategory>(category, true, out var cat) || !Enum.IsDefined(cat))
            throw new DomainException("Choose a valid document type.");

        var cleaned = TripDocument.CleanFileName(fileName);
        var ext = Path.GetExtension(cleaned);
        var contentType = DocumentFileRules.ContentTypeFor(ext)
            ?? throw new DomainException($"This kind of file is not allowed. Allowed: {string.Join(", ", DocumentFileRules.AllowedExtensions)}.");

        if (await _context.TripDocuments.CountAsync(d => d.TripId == tripId, ct) >= TripDocument.MaxPerTrip)
            throw new DomainException($"A trip can hold at most {TripDocument.MaxPerTrip} documents. Delete one first.");

        // Never trust the declared length: read at most one byte past the limit.
        using var buffer = new MemoryStream();
        await content.CopyToAsync(new LimitedWriteStream(buffer, TripDocument.MaxBytes), ct);
        if (buffer.Length == 0) throw new DomainException("The file is empty.");
        if (!DocumentFileRules.LooksLike(ext, buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, 8192))))
            throw new DomainException("The file's contents do not match its type.");

        var key = Guid.NewGuid().ToString("N") + ext.ToLowerInvariant();
        var doc = TripDocument.Create(tripId, userId, cleaned, contentType, buffer.Length, cat, key);

        buffer.Position = 0;
        await _storage.SaveAsync(key, buffer, ct);
        try
        {
            _context.TripDocuments.Add(doc);
            await _notifier.NotifyAsync(userId, trip.Members.Select(m => m.UserId), "document_added",
                $"{{actor}} added a document to \"{trip.Name}\": {doc.FileName}", tripId, ct);
            await _context.SaveChangesAsync(ct);
        }
        catch
        {
            await _storage.DeleteAsync(key, CancellationToken.None); // do not leave a file nobody can reach
            throw;
        }
        return await BuildAsync(trip, userId, role, ct);
    }

    public async Task<DocumentDownload> DownloadAsync(Guid userId, Guid tripId, Guid documentId, CancellationToken ct)
    {
        await TripAccess.LoadAsync(_context, userId, tripId, false, "", ct);
        var doc = await _context.TripDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == documentId && d.TripId == tripId, ct)
            ?? throw new NotFoundException("Document", documentId);
        var stream = await _storage.OpenAsync(doc.StorageKey, ct) ?? throw new NotFoundException("Document", documentId);
        return new DocumentDownload(stream, doc.FileName, doc.ContentType);
    }

    public async Task<DocumentsDto> DeleteAsync(Guid userId, Guid tripId, Guid documentId, CancellationToken ct)
    {
        var (trip, role) = await TripAccess.LoadAsync(_context, userId, tripId, false, "", ct);
        if (!trip.CanEdit) throw new DomainException("This trip is closed, so documents can no longer be removed.");
        var doc = await _context.TripDocuments.FirstOrDefaultAsync(d => d.Id == documentId && d.TripId == tripId, ct)
            ?? throw new NotFoundException("Document", documentId);
        if (doc.UploadedById != userId && role != TripRole.TripManager)
            throw new ForbiddenException("Only the person who added a document, or a trip manager, can remove it.");
        _context.TripDocuments.Remove(doc); // soft delete
        await _context.SaveChangesAsync(ct);
        await _storage.DeleteAsync(doc.StorageKey, ct);
        return await BuildAsync(trip, userId, role, ct);
    }

    private async Task<DocumentsDto> BuildAsync(Trip trip, Guid userId, TripRole role, CancellationToken ct)
    {
        var docs = await _context.TripDocuments.AsNoTracking().Where(d => d.TripId == trip.Id).ToListAsync(ct);
        var names = await TripAccess.NamesAsync(_context, docs.Select(d => d.UploadedById), ct);
        var list = docs.OrderByDescending(d => d.CreatedAt).Select(d => new DocumentDto(
            d.Id, d.FileName, d.Category.ToString(), d.ContentType, d.SizeBytes, d.UploadedById,
            names.GetValueOrDefault(d.UploadedById, "Former member"), d.CreatedAt,
            trip.CanEdit && (d.UploadedById == userId || role == TripRole.TripManager))).ToList();
        return new DocumentsDto(trip.Id, list, trip.CanEdit, TripDocument.MaxBytes, TripDocument.MaxPerTrip, DocumentFileRules.AllowedExtensions);
    }

    /// <summary>Accepts bytes until the limit, then fails, so an oversized upload is cut off instead of buffered.</summary>
    private sealed class LimitedWriteStream(MemoryStream inner, long max) : Stream
    {
        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (inner.Length + buffer.Length > max) throw new DomainException("The file is larger than 10 MB.");
            inner.Write(buffer);
        }
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default) { Write(buffer.Span); return ValueTask.CompletedTask; }
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct) { Write(buffer.AsSpan(offset, count)); return Task.CompletedTask; }
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => inner.Length;
        public override long Position { get => inner.Position; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
