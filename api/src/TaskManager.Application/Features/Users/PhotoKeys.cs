using TaskManager.Application.Features.Users.Models;

namespace TaskManager.Application.Features.Users;

public static class PhotoKeys
{
    /// <summary>A new key per upload, so a replaced photo is never served from a stale cache.</summary>
    public static string Create(Guid userId, ImageFormat format) =>
        $"users/{userId:N}/{Guid.NewGuid():N}.{format.Extension}";

    public static string? VersionOf(string? photoKey) =>
        photoKey is null ? null : Path.GetFileNameWithoutExtension(photoKey);
}
