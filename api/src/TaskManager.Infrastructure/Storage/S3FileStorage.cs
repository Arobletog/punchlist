using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using TaskManager.Application.Abstractions;
using TaskManager.Infrastructure.Storage.Interfaces;

namespace TaskManager.Infrastructure.Storage;

/// <summary>Stores files as objects in an Amazon S3 bucket.</summary>
public sealed class S3FileStorage(IAmazonS3 client, string bucketName) : IFileStorage, IProvisionableStorage
{
    public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var request = new PutObjectRequest
        {
            BucketName = bucketName,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false
        };

        await client.PutObjectAsync(request, cancellationToken);
    }

    public async Task<StoredFile?> OpenReadAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var response = await client.GetObjectAsync(bucketName, key, cancellationToken);

            return new StoredFile(response.ResponseStream, response.Headers.ContentType);
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    // S3 answers a delete of a missing object with success, which is the behaviour the port asks for.
    public Task DeleteAsync(string key, CancellationToken cancellationToken) =>
        client.DeleteObjectAsync(bucketName, key, cancellationToken);

    public async Task EnsureCreatedAsync(CancellationToken cancellationToken)
    {
        if (!await AmazonS3Util.DoesS3BucketExistV2Async(client, bucketName))
        {
            await client.PutBucketAsync(bucketName, cancellationToken);
        }
    }
}
