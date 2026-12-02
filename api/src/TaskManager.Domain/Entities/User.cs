using TaskManager.Domain.Common;
using TaskManager.Domain.Enums;

namespace TaskManager.Domain.Entities;

public sealed class User : AuditableEntity
{
    public const int EmailMaxLength = 256;
    public const int FullNameMaxLength = 100;
    public const int PhotoKeyMaxLength = 200;

    // Required by EF Core.
    private User()
    {
    }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }

    /// <summary>When the user proved they own the email address; null until then.</summary>
    public DateTime? EmailConfirmedAt { get; private set; }

    /// <summary>Hash of the pending confirmation token. The token itself only exists in the email.</summary>
    public string? EmailConfirmationTokenHash { get; private set; }

    public DateTime? EmailConfirmationTokenExpiresAt { get; private set; }

    /// <summary>Hash of a pending password reset token. Like the confirmation token, the secret only exists in the email.</summary>
    public string? PasswordResetTokenHash { get; private set; }

    public DateTime? PasswordResetTokenExpiresAt { get; private set; }

    /// <summary>Key of the profile photo in the file storage; null when the user has no photo.</summary>
    public string? PhotoKey { get; private set; }

    public bool IsEmailConfirmed => EmailConfirmedAt is not null;

    public bool IsAdmin => Role == UserRole.Admin;

    public static User Create(string email, string fullName, string passwordHash, UserRole role = UserRole.User)
    {
        return new User
        {
            Id = Guid.NewGuid(),
            Email = NormalizeEmail(email),
            FullName = ValidateFullName(fullName),
            PasswordHash = ValidatePasswordHash(passwordHash),
            Role = ValidateRole(role)
        };
    }

    public void Rename(string fullName) => FullName = ValidateFullName(fullName);

    public void ChangeRole(UserRole role) => Role = ValidateRole(role);

    /// <summary>Sets a new password. A reset link that was still pending stops working.</summary>
    public void ChangePassword(string passwordHash)
    {
        PasswordHash = ValidatePasswordHash(passwordHash);
        ClearPasswordResetToken();
    }

    public void IssuePasswordResetToken(string tokenHash, DateTime expiresAtUtc)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            throw new DomainException("Password reset token hash is required.");
        }

        PasswordResetTokenHash = tokenHash;
        PasswordResetTokenExpiresAt = expiresAtUtc;
    }

    /// <summary>True when the token is the pending one and has not expired.</summary>
    public bool CanResetPasswordWith(string tokenHash, DateTime nowUtc) =>
        PasswordResetTokenHash is not null
        && PasswordResetTokenHash == tokenHash
        && PasswordResetTokenExpiresAt > nowUtc;

    /// <summary>
    /// Sets a new password when the token matches the pending one and has not expired. The token
    /// works once. Whoever opens the link has shown they can read the mailbox, so the email
    /// address counts as confirmed from then on.
    /// </summary>
    public bool ResetPassword(string tokenHash, string newPasswordHash, DateTime nowUtc)
    {
        if (!CanResetPasswordWith(tokenHash, nowUtc))
        {
            return false;
        }

        ChangePassword(newPasswordHash);
        MarkEmailConfirmed(nowUtc);

        return true;
    }

    /// <summary>
    /// Changes the email address. A different address has not been proven yet, so it must be confirmed again.
    /// </summary>
    /// <returns>True when the address actually changed.</returns>
    public bool ChangeEmail(string email)
    {
        var normalized = NormalizeEmail(email);

        if (normalized == Email)
        {
            return false;
        }

        Email = normalized;
        EmailConfirmedAt = null;
        ClearConfirmationToken();

        // A reset link was sent to the old address. It must not open the account under the new one.
        ClearPasswordResetToken();

        return true;
    }

    public void IssueEmailConfirmationToken(string tokenHash, DateTime expiresAtUtc)
    {
        if (IsEmailConfirmed)
        {
            throw new DomainException("The email address is already confirmed.");
        }

        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            throw new DomainException("Confirmation token hash is required.");
        }

        EmailConfirmationTokenHash = tokenHash;
        EmailConfirmationTokenExpiresAt = expiresAtUtc;
    }

    /// <summary>
    /// Confirms the email when the token matches the pending one and has not expired.
    /// Confirming an already confirmed address succeeds, so opening the link twice is harmless.
    /// </summary>
    public bool ConfirmEmail(string tokenHash, DateTime nowUtc)
    {
        if (IsEmailConfirmed)
        {
            return true;
        }

        var matches = EmailConfirmationTokenHash is not null
            && EmailConfirmationTokenHash == tokenHash
            && EmailConfirmationTokenExpiresAt > nowUtc;

        if (!matches)
        {
            return false;
        }

        MarkEmailConfirmed(nowUtc);
        return true;
    }

    public void MarkEmailConfirmed(DateTime nowUtc)
    {
        EmailConfirmedAt ??= nowUtc;
        ClearConfirmationToken();
    }

    public void SetPhoto(string photoKey)
    {
        if (string.IsNullOrWhiteSpace(photoKey))
        {
            throw new DomainException("Photo key is required.");
        }

        if (photoKey.Length > PhotoKeyMaxLength)
        {
            throw new DomainException($"Photo key must not exceed {PhotoKeyMaxLength} characters.");
        }

        PhotoKey = photoKey;
    }

    public void RemovePhoto() => PhotoKey = null;

    /// <summary>
    /// Emails are compared case-insensitively, so they are always stored trimmed and lower-cased.
    /// </summary>
    public static string NormalizeEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new DomainException("Email is required.");
        }

        var normalized = email.Trim().ToLowerInvariant();

        if (normalized.Length > EmailMaxLength)
        {
            throw new DomainException($"Email must not exceed {EmailMaxLength} characters.");
        }

        return normalized;
    }

    private void ClearPasswordResetToken()
    {
        PasswordResetTokenHash = null;
        PasswordResetTokenExpiresAt = null;
    }

    private void ClearConfirmationToken()
    {
        EmailConfirmationTokenHash = null;
        EmailConfirmationTokenExpiresAt = null;
    }

    private static string ValidateFullName(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new DomainException("Full name is required.");
        }

        var trimmed = fullName.Trim();

        if (trimmed.Length > FullNameMaxLength)
        {
            throw new DomainException($"Full name must not exceed {FullNameMaxLength} characters.");
        }

        return trimmed;
    }

    private static string ValidatePasswordHash(string passwordHash) =>
        string.IsNullOrWhiteSpace(passwordHash)
            ? throw new DomainException("Password hash is required.")
            : passwordHash;

    private static UserRole ValidateRole(UserRole role) =>
        Enum.IsDefined(role) ? role : throw new DomainException("Unknown user role.");
}
