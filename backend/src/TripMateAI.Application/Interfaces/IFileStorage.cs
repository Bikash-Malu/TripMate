namespace TripMateAI.Application.Interfaces;

/// <summary>Where uploaded bytes live. Keys are random names made by the application, never user input.</summary>
public interface IFileStorage
{
    Task SaveAsync(string key, Stream content, CancellationToken ct);
    /// <summary>Null when the file is not there.</summary>
    Task<Stream?> OpenAsync(string key, CancellationToken ct);
    /// <summary>Deleting a file that is not there is not an error.</summary>
    Task DeleteAsync(string key, CancellationToken ct);
}
