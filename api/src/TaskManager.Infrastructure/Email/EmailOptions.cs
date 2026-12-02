using System.ComponentModel.DataAnnotations;

namespace TaskManager.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    [Required]
    public string Host { get; init; } = string.Empty;

    [Range(1, 65535)]
    public int Port { get; init; } = 587;

    /// <summary>True to require TLS (STARTTLS). Off only for a local mail catcher.</summary>
    public bool UseTls { get; init; } = true;

    /// <summary>Optional. When empty, the client does not authenticate.</summary>
    public string? Username { get; init; }

    public string? Password { get; init; }

    [Required]
    [EmailAddress]
    public string FromAddress { get; init; } = string.Empty;

    public string FromName { get; init; } = "Punchlist";

    /// <summary>
    /// Page of the frontend that completes the confirmation. The user id and the token are appended
    /// as query parameters.
    /// </summary>
    [Required]
    [Url]
    public string ConfirmationUrl { get; init; } = string.Empty;

    /// <summary>Page of the frontend where a new password is chosen. Gets the same two query parameters.</summary>
    [Required]
    [Url]
    public string PasswordResetUrl { get; init; } = string.Empty;
}
