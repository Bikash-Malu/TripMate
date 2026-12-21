using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TripMateAI.Application.Common;
using TripMateAI.Application.DTOs;
using TripMateAI.Application.Interfaces;
using TripMateAI.Application.Services;

namespace TripMateAI.API.Controllers;

/// <summary>The multipart form for a photo upload.</summary>
public sealed class UploadPhotoForm
{
    public IFormFile? File { get; init; }
}

/// <summary>The signed-in user's own profile photo.</summary>
[Authorize]
[Route("api/profile/photo")]
public class ProfilePhotoController : BaseController
{
    private readonly IProfilePhotoService _photos;

    public ProfilePhotoController(IProfilePhotoService photos, ICurrentUser user)
        : base(user)
    {
        _photos = photos;
    }

    [HttpPut]
    [RequestSizeLimit(ProfilePhotoService.MaxBytes + 64 * 1024)] // the photo plus the form's own overhead
    public async Task<ActionResult<ApiResponse<UserDto>>> Upload([FromForm] UploadPhotoForm form, CancellationToken ct)
    {
        if (form.File is null || form.File.Length == 0)
            return BadRequest(ApiResponse<UserDto>.Fail(new ApiError("validation_error", "Choose a photo to upload.")));
        await using var stream = form.File.OpenReadStream();
        return Ok(ApiResponse<UserDto>.Ok(await _photos.UploadAsync(CurrentUserId, stream, ct)));
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var photo = await _photos.GetAsync(CurrentUserId, ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "private, max-age=3600";
        return File(photo.Content, photo.ContentType);
    }

    [HttpDelete]
    public async Task<ActionResult<ApiResponse<UserDto>>> Remove(CancellationToken ct)
        => Ok(ApiResponse<UserDto>.Ok(await _photos.RemoveAsync(CurrentUserId, ct)));
}
