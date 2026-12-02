using TaskManager.Domain.Entities;

namespace TaskManager.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string passwordHash, string password);
}

public sealed record AccessToken(string Value, DateTime ExpiresAtUtc);

public interface IJwtTokenGenerator
{
    AccessToken Generate(User user);
}

/// <summary>
/// The authenticated user making the current request.
/// </summary>
public interface ICurrentUser
{
    /// <summary>Id of the signed-in user. Throws when the request is anonymous.</summary>
    Guid UserId { get; }

    /// <summary>Id of the signed-in user, or null when the request is anonymous (or there is no request).</summary>
    Guid? UserIdOrNull { get; }

    /// <summary>Email of the signed-in user, or null when the request is anonymous.</summary>
    string? Email { get; }

    bool IsAdmin { get; }
}

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }

    DateOnly Today => DateOnly.FromDateTime(UtcNow);
}

/// <summary>A single-use secret sent by email, and the hash that is stored instead of it.</summary>
public sealed record SecureToken(string Value, string Hash);

public interface ISecureTokenGenerator
{
    SecureToken Generate();

    string Hash(string token);
}

/// <summary>
/// Sends the emails related to a user account. How they are written and delivered is an infrastructure concern.
/// </summary>
public interface IAccountEmailSender
{
    Task SendEmailConfirmationAsync(User user, string token, CancellationToken cancellationToken);

    Task SendPasswordResetAsync(User user, string token, CancellationToken cancellationToken);
}
