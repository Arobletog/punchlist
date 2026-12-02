using TaskManager.Application.Exceptions;
using TaskManager.Application.Features.Auth.Models;

namespace TaskManager.Application.Features.Auth;

/// <summary>The failures a password reset can end in, each with its stable code.</summary>
public static class PasswordResetErrors
{
    public static ValidationException InvalidLink() => new(
        nameof(ResetPasswordRequest.Token),
        "This password reset link is invalid or has expired. Request a new one.");
}
