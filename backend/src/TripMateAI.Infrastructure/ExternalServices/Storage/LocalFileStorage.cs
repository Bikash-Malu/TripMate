using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Infrastructure.ExternalServices.Storage;

public sealed class StorageOptions
{
    public const string Section = "Storage";
    /// <summary>Folder for uploaded files. Relative paths are under the application's folder. Keep it outside any web-served folder.</summary>
    public string RootPath { get; set; } = "App_Data/uploads";
}

/// <summary>
/// Files on local disk. Keys must look like what the application generates (hex, optional short extension), so a key
/// can never be a path that climbs out of the folder.
/// </summary>
public sealed partial class LocalFileStorage : IFileStorage
{
    private readonly IOptions<StorageOptions> _options;

    public LocalFileStorage(IOptions<StorageOptions> options)
    {
        _options = options;
    }

    [GeneratedRegex(@"^[0-9a-f]{32}(\.[a-z0-9]{1,5})?$")]
    private static partial Regex ValidKey();

    private string Root => Path.GetFullPath(_options.Value.RootPath, AppContext.BaseDirectory);

    private string PathFor(string key)
    {
        if (!ValidKey().IsMatch(key)) throw new ArgumentException("Invalid storage key.", nameof(key));
        return Path.Combine(Root, key);
    }

    public async Task SaveAsync(string key, Stream content, CancellationToken ct)
    {
        var path = PathFor(key);
        Directory.CreateDirectory(Root);
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(file, ct);
    }

    public Task<Stream?> OpenAsync(string key, CancellationToken ct)
    {
        var path = PathFor(key);
        return Task.FromResult<Stream?>(File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true) : null);
    }

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        var path = PathFor(key);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }
}
