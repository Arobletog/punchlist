using TaskManager.Application.Exceptions;

namespace TaskManager.Application.Features.Users;

/// <summary>The failures the Users feature can end in, each with its stable code.</summary>
public static class UserErrors
{
    public const string PhotoField = "Photo";
    public const string PhotoEmptyMessage = "Choose an image to upload.";
    public const string PhotoFormatMessage = "The photo must be a JPEG, PNG or WebP image.";

    public static readonly string PhotoTooLargeMessage =
        $"The photo must not be larger than {PhotoRules.MaxSizeBytes / (1024 * 1024)} MB.";

    public static NotFoundException NotFound() => new("user.not_found", "The user was not found.");

    public static ForbiddenException AdminRequired() =>
        new("user.admin_required", "Only administrators can manage users.");

    public static ForbiddenException NotAllowed() =>
        new("user.not_allowed", "You can only change your own account.");

    public static ConflictException EmailTaken() =>
        new("user.email_taken", "Another account already uses this email.");

    public static ConflictException CannotDeleteSelf() =>
        new("user.cannot_delete_self", "You cannot delete your own account.");

    public static ConflictException CannotChangeOwnRole() =>
        new("user.cannot_change_own_role", "You cannot change your own role.");

    public static ConflictException CannotChangeOwnEmail() =>
        new("user.cannot_change_own_email", "You cannot change your own email address.");

    public static NotFoundException PhotoNotFound() => new("user.photo_not_found", "This user has no photo.");

    public static ValidationException PhotoTooLarge() => new(PhotoField, PhotoTooLargeMessage);

    public static ValidationException PhotoFormatNotSupported() => new(PhotoField, PhotoFormatMessage);
}
