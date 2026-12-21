using Microsoft.Extensions.Options;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Infrastructure.ExternalServices.Storage;

public sealed class StorageOptions
{
    public const string Section = "Storage";
    /// <summary>Folder for uploaded files. Relative paths are under the application's folder. Keep it outside any web-served folder.</summary>
    public string RootPath { get; set; } = "App_Data/uploads";
    /// <summary>Set to an Azure Blob Storage account address (https://name.blob.core.windows.net) to keep files there instead of on disk.</summary>
    public string BlobServiceUri { get; set; } = "";
    /// <summary>The blob container used when <see cref="BlobServiceUri"/> is set.</summary>
    public string Container { get; set; } = "uploads";
}

/// <summary>
/// Files on local disk. Keys must look like what the application generates (hex, optional short extension), so a key
/// can never be a path that climbs out of the folder.
/// </summary>
public sealed class LocalFileStorage : IFileStorage
{
    private readonly IOptions<StorageOptions> _options;

    public LocalFileStorage(IOptions<StorageOptions> options)
    {
        _options = options;
    }

    private string Root => Path.GetFullPath(_options.Value.RootPath, AppContext.BaseDirectory);

    private string PathFor(string key)
    {
        return Path.Combine(Root, StorageKey.Validate(key));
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
