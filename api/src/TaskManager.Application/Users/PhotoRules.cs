namespace TaskManager.Application.Users;

public sealed record ImageFormat(string ContentType, string Extension);

public static class PhotoRules
{
    public const long MaxSizeBytes = 2 * 1024 * 1024;

    private static readonly ImageFormat Jpeg = new("image/jpeg", "jpg");
    private static readonly ImageFormat Png = new("image/png", "png");
    private static readonly ImageFormat WebP = new("image/webp", "webp");

    /// <summary>
    /// Recognises an image by its first bytes. The file name and the content type sent by the client
    /// are ignored: both are trivial to fake, and the stored content type is later served to browsers.
    /// </summary>
    public static ImageFormat? DetectFormat(ReadOnlySpan<byte> content)
    {
        if (content.StartsWith<byte>([0xFF, 0xD8, 0xFF]))
        {
            return Jpeg;
        }

        if (content.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return Png;
        }

        // RIFF container: "RIFF", four bytes of size, then "WEBP".
        if (content.Length >= 12 && content[..4].SequenceEqual("RIFF"u8) && content[8..12].SequenceEqual("WEBP"u8))
        {
            return WebP;
        }

        return null;
    }
}

public static class PhotoKeys
{
    /// <summary>A new key per upload, so a replaced photo is never served from a stale cache.</summary>
    public static string Create(Guid userId, ImageFormat format) =>
        $"users/{userId:N}/{Guid.NewGuid():N}.{format.Extension}";

    public static string? VersionOf(string? photoKey) =>
        photoKey is null ? null : Path.GetFileNameWithoutExtension(photoKey);
}
