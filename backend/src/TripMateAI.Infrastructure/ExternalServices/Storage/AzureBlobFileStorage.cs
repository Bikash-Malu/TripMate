using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;
using TripMateAI.Application.Interfaces;

namespace TripMateAI.Infrastructure.ExternalServices.Storage;

/// <summary>
/// Files in an Azure Blob Storage container, reached with the app's managed identity (no keys or connection strings).
/// Used when <c>Storage:BlobServiceUri</c> is set; otherwise files stay on local disk.
/// </summary>
public sealed class AzureBlobFileStorage : IFileStorage
{
    private readonly BlobContainerClient _container;

    public AzureBlobFileStorage(IOptions<StorageOptions> options)
    {
        var o = options.Value;
        _container = new BlobServiceClient(new Uri(o.BlobServiceUri), new DefaultAzureCredential())
            .GetBlobContainerClient(o.Container);
    }

    public async Task SaveAsync(string key, Stream content, CancellationToken ct)
    {
        var blob = _container.GetBlobClient(StorageKey.Validate(key));
        // Never overwrite: a key is written once.
        await blob.UploadAsync(content, new BlobUploadOptions { Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All } }, ct);
    }

    public async Task<Stream?> OpenAsync(string key, CancellationToken ct)
    {
        try
        {
            var result = await _container.GetBlobClient(StorageKey.Validate(key)).DownloadStreamingAsync(cancellationToken: ct);
            return result.Value.Content;
        }
        catch (RequestFailedException e) when (e.Status == 404)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken ct)
        => await _container.GetBlobClient(StorageKey.Validate(key)).DeleteIfExistsAsync(cancellationToken: ct);
}
