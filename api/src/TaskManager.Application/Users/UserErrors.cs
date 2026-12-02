using TaskManager.Application.Common;

namespace TaskManager.Application.Users;

public static class UserErrors
{
    public static readonly Error NotFound = Error.NotFound("user.not_found", "The user no longer exists.");

    public static readonly Error AdminRequired =
        Error.Forbidden("user.admin_required", "Only administrators can manage users.");

    public static readonly Error NotAllowed =
        Error.Forbidden("user.not_allowed", "You can only change your own account.");

    public static readonly Error EmailTaken =
        Error.Conflict("user.email_taken", "Another account already uses this email.");

    public static readonly Error CannotDeleteSelf =
        Error.Conflict("user.cannot_delete_self", "You cannot delete your own account.");

    public static readonly Error CannotChangeOwnRole =
        Error.Conflict("user.cannot_change_own_role", "You cannot change your own role.");

    public static readonly Error PhotoNotFound =
        Error.NotFound("user.photo_not_found", "This user has no photo.");

    public static readonly Error PhotoEmpty = Photo("Choose an image to upload.");

    public static readonly Error PhotoTooLarge =
        Photo($"The photo must not be larger than {PhotoRules.MaxSizeBytes / (1024 * 1024)} MB.");

    public static readonly Error PhotoFormatNotSupported = Photo("The photo must be a JPEG, PNG or WebP image.");

    private static Error Photo(string message) => Error.Validation("Photo", message);
}
