using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Options;
using TaskManager.Application.Abstractions;

namespace TaskManager.Infrastructure.Storage;

/// <summary>
/// Creates the <see cref="IFileStorage"/> for a cloud provider. The rest of the application only
/// ever sees <see cref="IFileStorage"/>; this is the one place that knows which providers exist.
/// </summary>
public interface IFileStorageFactory
{
    /// <summary>Creates the storage for the configured provider (<see cref="StorageOptions.Provider"/>).</summary>
    IFileStorage Create();

    IFileStorage Create(StorageProvider provider);
}

public sealed class FileStorageFactory(IOptions<StorageOptions> options) : IFileStorageFactory
{
    private readonly StorageOptions _options = options.Value;

    public IFileStorage Create() => Create(_options.Provider);

    public IFileStorage Create(StorageProvider provider) => provider switch
    {
        StorageProvider.Aws => CreateS3Storage(_options.Aws),
        StorageProvider.Azure => CreateAzureBlobStorage(_options.Azure),
        _ => throw new NotSupportedException($"Storage provider '{provider}' is not supported.")
    };

    private static S3FileStorage CreateS3Storage(AwsS3Options options)
    {
        Require(options.BucketName, "Storage:Aws:BucketName");

        var config = new AmazonS3Config();

        if (string.IsNullOrWhiteSpace(options.ServiceUrl))
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(options.Region);
        }
        else
        {
            // An S3-compatible endpoint (local emulator): address buckets by path, and do not send the
            // newer optional checksums, which emulators do not all understand.
            config.ServiceURL = options.ServiceUrl;
            config.AuthenticationRegion = options.Region;
            config.ForcePathStyle = true;
            config.RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED;
            config.ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED;
        }

        var client = string.IsNullOrWhiteSpace(options.AccessKey)
            ? new AmazonS3Client(config)
            : new AmazonS3Client(new BasicAWSCredentials(options.AccessKey, options.SecretKey), config);

        return new S3FileStorage(client, options.BucketName);
    }

    private static AzureBlobFileStorage CreateAzureBlobStorage(AzureBlobOptions options)
    {
        Require(options.ConnectionString, "Storage:Azure:ConnectionString");
        Require(options.ContainerName, "Storage:Azure:ContainerName");

        return new AzureBlobFileStorage(new BlobContainerClient(options.ConnectionString, options.ContainerName));
    }

    private static void Require(string? value, string settingName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"The setting '{settingName}' is required for the selected storage.");
        }
    }
}
