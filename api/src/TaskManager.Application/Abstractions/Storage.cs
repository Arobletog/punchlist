namespace TaskManager.Application.Abstractions;

/// <summary>A file read from the storage. The caller owns the stream and must dispose it.</summary>
public sealed record StoredFile(Stream Content, string ContentType);

/// <summary>
/// Remote file storage. The business logic does not know (or care) which cloud provider is behind it.
/// </summary>
public interface IFileStorage
{
    Task UploadAsync(string key, Stream content, string contentType, CancellationToken cancellationToken);

    /// <summary>Returns null when no file exists under the key.</summary>
    Task<StoredFile?> OpenReadAsync(string key, CancellationToken cancellationToken);

    /// <summary>Deleting a file that does not exist is not an error.</summary>
    Task DeleteAsync(string key, CancellationToken cancellationToken);
}
