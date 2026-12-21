using TripMateAI.Domain.Common;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Domain.Entities;

public enum DocumentCategory { Ticket = 0, Booking = 1, Insurance = 2, Visa = 3, Identity = 4, Other = 5 }

/// <summary>
/// A file shared with everyone on a trip (a ticket, a booking confirmation...). The bytes live in file storage under
/// <see cref="StorageKey"/>, a random name; the name the user chose is only ever shown, never used as a path.
/// </summary>
public class TripDocument : AuditableEntity
{
    public const long MaxBytes = 10 * 1024 * 1024;
    public const int MaxPerTrip = 50;
    public const int MaxFileNameLength = 200;

    private TripDocument() { }

    public static TripDocument Create(Guid tripId, Guid uploadedById, string fileName, string contentType, long sizeBytes,
        DocumentCategory category, string storageKey)
    {
        if (sizeBytes <= 0) throw new DomainException("The file is empty.");
        if (sizeBytes > MaxBytes) throw new DomainException("The file is larger than 10 MB.");
        if (!Enum.IsDefined(category)) throw new DomainException("Choose a valid document type.");
        var name = CleanFileName(fileName);
        if (name.Length == 0) throw new DomainException("The file needs a name.");
        return new TripDocument
        {
            TripId = tripId, UploadedById = uploadedById, FileName = name, ContentType = contentType,
            SizeBytes = sizeBytes, Category = category, StorageKey = storageKey,
        };
    }

    public Guid TripId { get; private set; }
    public Guid UploadedById { get; private set; }
    public string FileName { get; private set; } = default!;
    public string ContentType { get; private set; } = default!;
    public long SizeBytes { get; private set; }
    public DocumentCategory Category { get; private set; }
    public string StorageKey { get; private set; } = default!;

    /// <summary>Drops any folder part and control characters, and shortens to the column size while keeping the extension.</summary>
    public static string CleanFileName(string? raw)
    {
        var name = (raw ?? "").Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim().Trim('.');
        if (name.Length <= MaxFileNameLength) return name;
        var ext = Path.GetExtension(name);
        if (ext.Length > 10) ext = "";
        return name[..(MaxFileNameLength - ext.Length)] + ext;
    }
}
