using System.Net;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using TaskManager.Application.Abstractions;
using TaskManager.Infrastructure.Storage.Interfaces;

namespace TaskManager.Infrastructure.Storage;

/// <summary>Stores files as blobs in an Azure Blob Storage container.</summary>
public sealed class AzureBlobFileStorage(BlobContainerClient container) : IFileStorage, IProvisionableStorage
{
    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var options = new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } };

        await container.GetBlobClient(key).UploadAsync(content, options, cancellationToken);
    }

    public async Task<StoredFile?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var response = await container.GetBlobClient(key).DownloadStreamingAsync(cancellationToken: cancellationToken);

            return new StoredFile(response.Value.Content, response.Value.Details.ContentType);
        }
        catch (RequestFailedException exception) when (exception.Status == (int)HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken) =>
        container.GetBlobClient(key).DeleteIfExistsAsync(cancellationToken: cancellationToken);

    public Task EnsureCreatedAsync(CancellationToken cancellationToken) =>
        container.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
}
