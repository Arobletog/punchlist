using TaskManager.Application.Exceptions;
using TaskManager.Application.Features.Auth.Models;

namespace TaskManager.Application.Features.Auth;

/// <summary>The failures signing up and signing in can end in, each with its stable code.</summary>
public static class AuthErrors
{
    public static ConflictException EmailAlreadyRegistered() =>
        new("auth.email_taken", "An account with this email already exists.");

    public static UnauthorizedException InvalidCredentials() =>
        new("auth.invalid_credentials", "Invalid email or password.");

    public static ForbiddenException EmailNotConfirmed() => new(
        "auth.email_not_confirmed",
        "Confirm your email address before signing in. Check your inbox for the confirmation link.");

    public static ValidationException InvalidConfirmationLink() => new(
        nameof(ConfirmEmailRequest.Token),
        "This confirmation link is invalid or has expired. Request a new one.");
}
