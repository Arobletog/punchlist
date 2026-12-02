using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Features.Users.Models;

/// <param name="PhotoVersion">
/// Null when the user has no photo. Changes with every upload, so clients can use it to bust caches.
/// </param>
public sealed record UserDto(
    Guid Id,
    string Email,
    string FullName,
    UserRole Role,
    bool IsEmailConfirmed,
    string? PhotoVersion,
    DateTime CreatedAt)
{
    public static UserDto FromEntity(User user) => new(
        user.Id,
        user.Email,
        user.FullName,
        user.Role,
        user.IsEmailConfirmed,
        PhotoKeys.VersionOf(user.PhotoKey),
        user.CreatedAt);
}
