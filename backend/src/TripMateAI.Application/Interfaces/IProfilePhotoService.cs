using TripMateAI.Application.DTOs;

namespace TripMateAI.Application.Interfaces;

/// <summary>The signed-in user's own profile photo. Photos are private: only the owner can read one.</summary>
public interface IProfilePhotoService
{
    Task<UserDto> UploadAsync(Guid userId, Stream content, CancellationToken ct);
    Task<DocumentDownload> GetAsync(Guid userId, CancellationToken ct);
    Task<UserDto> RemoveAsync(Guid userId, CancellationToken ct);
}
