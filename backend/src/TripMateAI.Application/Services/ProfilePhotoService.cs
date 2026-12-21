using Microsoft.EntityFrameworkCore;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Domain.Exceptions;

namespace TripMateAI.Application.Services;

public sealed class ProfilePhotoService : IProfilePhotoService
{
    public const int MaxBytes = 2 * 1024 * 1024;

    private readonly IAppDbContext _context;
    private readonly IFileStorage _storage;
    private readonly IDateTimeProvider _clock;

    public ProfilePhotoService(IAppDbContext context, IFileStorage storage, IDateTimeProvider clock)
    {
        _context = context;
        _storage = storage;
        _clock = clock;
    }

    public async Task<UserDto> UploadAsync(Guid userId, Stream content, CancellationToken ct)
    {
        var user = await LoadAsync(userId, ct);

        // Read at most one byte past the limit; the declared length is never trusted.
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await content.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxBytes) throw new DomainException("The photo is larger than 2 MB.");
            buffer.Write(chunk, 0, read);
        }
        if (buffer.Length == 0) throw new DomainException("The file is empty.");

        // The file's own bytes decide its type, not the name the browser sent.
        var (extension, contentType) = Detect(buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, 16)))
            ?? throw new DomainException("Choose a JPG, PNG or WebP image.");

        var oldKey = user.Profile.PhotoKey;
        var key = $"{Guid.NewGuid():N}{extension}"; // the same 32-hex shape every stored file uses
        buffer.Position = 0;
        await _storage.SaveAsync(key, buffer, ct);
        try
        {
            user.Profile.SetPhoto(key, contentType, _clock.UtcNow);
            await _context.SaveChangesAsync(ct);
        }
        catch
        {
            await _storage.DeleteAsync(key, CancellationToken.None); // do not leave a file nobody can reach
            throw;
        }
        if (oldKey is not null) await _storage.DeleteAsync(oldKey, ct);
        return ToDto(user);
    }

    public async Task<DocumentDownload> GetAsync(Guid userId, CancellationToken ct)
    {
        var profile = (await _context.Users.Include(u => u.Profile).AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct))?.Profile;
        if (profile?.PhotoKey is null) throw new NotFoundException("Profile photo", userId);
        var stream = await _storage.OpenAsync(profile.PhotoKey, ct) ?? throw new NotFoundException("Profile photo", userId);
        return new DocumentDownload(stream, "profile-photo", profile.PhotoContentType ?? "application/octet-stream");
    }

    public async Task<UserDto> RemoveAsync(Guid userId, CancellationToken ct)
    {
        var user = await LoadAsync(userId, ct);
        var oldKey = user.Profile.PhotoKey;
        user.Profile.ClearPhoto();
        await _context.SaveChangesAsync(ct);
        if (oldKey is not null) await _storage.DeleteAsync(oldKey, ct);
        return ToDto(user);
    }

    private async Task<Domain.Entities.User> LoadAsync(Guid userId, CancellationToken ct)
        => await _context.Users.Include(u => u.Profile).FirstOrDefaultAsync(u => u.Id == userId, ct)
           ?? throw new NotFoundException("User", userId);

    private static (string Extension, string ContentType)? Detect(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return (".jpg", "image/jpeg");
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return (".png", "image/png");
        if (b.Length >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P')
            return (".webp", "image/webp");
        return null;
    }

    private static UserDto ToDto(Domain.Entities.User u) => new(u.Id, u.Email, u.FirstName, u.LastName, u.PhoneNumber,
        u.Profile.Bio, u.Profile.HomeCity, u.Profile.PreferredCurrency, u.Profile.PhotoUpdatedAtUtc);
}
