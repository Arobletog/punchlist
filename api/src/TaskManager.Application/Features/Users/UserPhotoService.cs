using FluentValidation;
using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Application.Features.Users.Interfaces;
using TaskManager.Application.Features.Users.Models;

namespace TaskManager.Application.Features.Users;

public sealed class UserPhotoService(
    IUserRepository users,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IFileStorage fileStorage,
    IValidator<PhotoUpload> uploadValidator,
    ILogger<UserPhotoService> logger) : IUserPhotoService
{
    public async Task<UserDto> UploadAsync(
        Guid userId,
        PhotoUpload upload,
        CancellationToken cancellationToken)
    {
        if (!CanManagePhotoOf(userId))
        {
            throw UserErrors.NotAllowed();
        }

        await uploadValidator.EnsureValidAsync(upload, cancellationToken);

        // Buffered so the format can be inspected before anything leaves for the storage. The declared
        // length was checked above, but it comes from the client, so the copy is bounded as well.
        using var content = new MemoryStream();
        await CopyAtMostAsync(upload.Content, content, PhotoRules.MaxSizeBytes + 1, cancellationToken);

        if (content.Length > PhotoRules.MaxSizeBytes)
        {
            throw UserErrors.PhotoTooLarge();
        }

        if (PhotoRules.DetectFormat(content.GetBuffer().AsSpan(0, (int)content.Length)) is not { } format)
        {
            throw UserErrors.PhotoFormatNotSupported();
        }

        var user = await users.GetByIdAsync(userId, cancellationToken) ?? throw UserErrors.NotFound();

        var previousKey = user.PhotoKey;
        var newKey = PhotoKeys.Create(user.Id, format);

        content.Position = 0;
        await fileStorage.UploadAsync(newKey, content, format.ContentType, cancellationToken);

        user.SetPhoto(newKey);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await DeleteQuietlyAsync(previousKey);

        return UserDto.FromEntity(user);
    }

    public async Task<UserDto> RemoveAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!CanManagePhotoOf(userId))
        {
            throw UserErrors.NotAllowed();
        }

        var user = await users.GetByIdAsync(userId, cancellationToken) ?? throw UserErrors.NotFound();

        var previousKey = user.PhotoKey;

        user.RemovePhoto();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await DeleteQuietlyAsync(previousKey);

        return UserDto.FromEntity(user);
    }

    public async Task<StoredFile> OpenAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);

        if (user?.PhotoKey is null)
        {
            throw UserErrors.PhotoNotFound();
        }

        var file = await fileStorage.OpenReadAsync(user.PhotoKey, cancellationToken);

        return file ?? throw UserErrors.PhotoNotFound();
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
    private async Task DeleteQuietlyAsync(string? photoKey)
    {
        if (photoKey is null)
        {
            return;
        }

        try
        {
            await fileStorage.DeleteAsync(photoKey, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not delete the replaced photo {PhotoKey}.", photoKey);
        }
    }
}
