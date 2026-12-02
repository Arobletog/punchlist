using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Users;

/// <summary>
/// Profile photos. A user manages their own photo; an administrator can manage anyone's.
/// The files live in remote storage (see <see cref="IFileStorage"/>); the user only keeps the key.
/// </summary>
public interface IUserPhotoService
{
    Task<Result<UserDto>> UploadAsync(Guid userId, PhotoUpload upload, CancellationToken cancellationToken);

    Task<Result<UserDto>> RemoveAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Opens a user's photo. Deliberately public: the login page shows the photo before anyone has
    /// signed in, and browsers do not send bearer tokens for images.
    /// </summary>
    Task<Result<StoredFile>> OpenAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class UserPhotoService(
    IUserRepository users,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IFileStorage fileStorage,
    ILogger<UserPhotoService> logger) : IUserPhotoService
{
    public async Task<Result<UserDto>> UploadAsync(
        Guid userId,
        PhotoUpload upload,
        CancellationToken cancellationToken)
    {
        if (!CanManagePhotoOf(userId))
        {
            return UserErrors.NotAllowed;
        }

        if (upload.Length <= 0)
        {
            return UserErrors.PhotoEmpty;
        }

        if (upload.Length > PhotoRules.MaxSizeBytes)
        {
            return UserErrors.PhotoTooLarge;
        }

        // Buffered so the format can be inspected before anything leaves for the storage. The declared
        // length was checked above, but it comes from the client, so the copy is bounded as well.
        using var content = new MemoryStream();
        await CopyAtMostAsync(upload.Content, content, PhotoRules.MaxSizeBytes + 1, cancellationToken);

        if (content.Length > PhotoRules.MaxSizeBytes)
        {
            return UserErrors.PhotoTooLarge;
        }

        if (PhotoRules.DetectFormat(content.GetBuffer().AsSpan(0, (int)content.Length)) is not { } format)
        {
            return UserErrors.PhotoFormatNotSupported;
        }

        var user = await users.GetByIdAsync(userId, cancellationToken);

        if (user is null)
        {
            return UserErrors.NotFound;
        }

        var previousKey = user.PhotoKey;
        var newKey = PhotoKeys.Create(user.Id, format);

        content.Position = 0;
        await fileStorage.UploadAsync(newKey, content, format.ContentType, cancellationToken);

        user.SetPhoto(newKey);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await DeleteQuietlyAsync(previousKey, cancellationToken);

        return UserDto.FromEntity(user);
    }

    public async Task<Result<UserDto>> RemoveAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!CanManagePhotoOf(userId))
        {
            return UserErrors.NotAllowed;
        }

        var user = await users.GetByIdAsync(userId, cancellationToken);

        if (user is null)
        {
            return UserErrors.NotFound;
        }

        var previousKey = user.PhotoKey;

        user.RemovePhoto();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await DeleteQuietlyAsync(previousKey, cancellationToken);

        return UserDto.FromEntity(user);
    }

    public async Task<Result<StoredFile>> OpenAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);

        if (user?.PhotoKey is null)
        {
            return UserErrors.PhotoNotFound;
        }

        var file = await fileStorage.OpenReadAsync(user.PhotoKey, cancellationToken);

        return file is null ? UserErrors.PhotoNotFound : file;
    }

    private bool CanManagePhotoOf(Guid userId) => userId == currentUser.UserId || currentUser.IsAdmin;

    private static async Task CopyAtMostAsync(
        Stream source,
        Stream destination,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        long copied = 0;
        int read;

        while (copied < maxBytes &&
               (read = await source.ReadAsync(
                   buffer.AsMemory(0, (int)Math.Min(buffer.Length, maxBytes - copied)), cancellationToken)) > 0)
        {
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            copied += read;
        }
    }

    /// <summary>
    /// The database no longer points at this file, so failing to delete it only leaves an orphan
    /// behind. That is logged rather than reported to the user as a failed request.
    /// </summary>
    private async Task DeleteQuietlyAsync(string? photoKey, CancellationToken cancellationToken)
    {
        if (photoKey is null)
        {
            return;
        }

        try
        {
            await fileStorage.DeleteAsync(photoKey, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Could not delete the replaced photo {PhotoKey}.", photoKey);
        }
    }
}
