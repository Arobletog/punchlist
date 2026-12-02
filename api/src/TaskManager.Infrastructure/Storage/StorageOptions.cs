namespace TaskManager.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Which cloud stores the files. Amazon S3 unless configured otherwise.</summary>
    public StorageProvider Provider { get; init; } = StorageProvider.Aws;

    public AwsS3Options Aws { get; init; } = new();

    public AzureBlobOptions Azure { get; init; } = new();
}
