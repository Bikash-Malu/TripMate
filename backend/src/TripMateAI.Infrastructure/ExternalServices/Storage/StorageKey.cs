using System.Text.RegularExpressions;

namespace TripMateAI.Infrastructure.ExternalServices.Storage;

/// <summary>
/// The only shape of key the application generates: 32 hex characters and an optional short extension. Every storage
/// (disk or Azure Blob) checks it, so a key can never be a path that climbs out of its folder or a surprising blob name.
/// </summary>
public static partial class StorageKey
{
    [GeneratedRegex(@"^[0-9a-f]{32}(\.[a-z0-9]{1,5})?$")]
    private static partial Regex Valid();

    public static string Validate(string key)
        => Valid().IsMatch(key) ? key : throw new ArgumentException("Invalid storage key.", nameof(key));
}
