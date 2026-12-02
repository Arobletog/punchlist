using TaskManager.Application.Abstractions;
using TaskManager.Application.Features.Users.Models;

namespace TaskManager.Application.Features.Users.Interfaces;

/// <summary>
/// Profile photos. A user manages their own photo; an administrator can manage anyone's.
/// The files live in remote storage (see <see cref="IFileStorage"/>); the user only keeps the key.
/// </summary>
public interface IUserPhotoService
{
    Task<UserDto> UploadAsync(Guid userId, PhotoUpload upload, CancellationToken cancellationToken);

    Task<UserDto> RemoveAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Opens a user's photo. Deliberately public: the login page shows the photo before anyone has
    /// signed in, and browsers do not send bearer tokens for images.
    /// </summary>
    Task<StoredFile> OpenAsync(Guid userId, CancellationToken cancellationToken);
}
