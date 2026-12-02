namespace TaskManager.Infrastructure.Storage;

public sealed class AwsS3Options
{
    public string BucketName { get; init; } = string.Empty;

    public string Region { get; init; } = "us-east-1";

    /// <summary>
    /// Only for S3-compatible endpoints such as a local emulator. Leave empty to use Amazon S3 itself.
    /// </summary>
    public string? ServiceUrl { get; init; }

    /// <summary>
    /// Optional static credentials. When empty, the AWS SDK's default chain is used (environment
    /// variables, shared profile, IAM role), which is what a deployed environment should rely on.
    /// </summary>
    public string? AccessKey { get; init; }

    public string? SecretKey { get; init; }
}
