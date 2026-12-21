using TripMateAI.Domain.Common;

namespace TripMateAI.Domain.Entities;

public class UserProfile : AuditableEntity
{
    private UserProfile() { }
    internal UserProfile(Guid userId) { UserId = userId; PreferredCurrency = "INR"; }

    public Guid UserId { get; private set; }
    public string? Bio { get; private set; }
    public string? HomeCity { get; private set; }
    public string PreferredCurrency { get; private set; } = "INR";

    /// <summary>Where the profile photo is stored (a random name, never user input). Null when there is no photo.</summary>
    public string? PhotoKey { get; private set; }
    public string? PhotoContentType { get; private set; }
    public DateTime? PhotoUpdatedAtUtc { get; private set; }
    public bool HasPhoto => PhotoKey is not null;

    public void SetPhoto(string key, string contentType, DateTime nowUtc)
    {
        PhotoKey = key;
        PhotoContentType = contentType;
        PhotoUpdatedAtUtc = nowUtc;
    }

    public void ClearPhoto()
    {
        PhotoKey = null;
        PhotoContentType = null;
        PhotoUpdatedAtUtc = null;
    }

    public void Update(string? bio, string? homeCity, string preferredCurrency)
    {
        Bio = string.IsNullOrWhiteSpace(bio) ? null : bio.Trim();
        HomeCity = string.IsNullOrWhiteSpace(homeCity) ? null : homeCity.Trim();
        PreferredCurrency = preferredCurrency.ToUpperInvariant();
    }
}
