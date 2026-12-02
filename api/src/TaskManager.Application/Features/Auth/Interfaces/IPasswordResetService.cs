using TaskManager.Application.Features.Auth.Models;

namespace TaskManager.Application.Features.Auth.Interfaces;

/// <summary>"I forgot my password": email a single-use link, then let its holder choose a new password.</summary>
public interface IPasswordResetService
{
    /// <summary>
    /// Emails a reset link when the address belongs to an account. Answers the same either way,
    /// so it cannot be used to find out which addresses are registered.
    /// </summary>
    Task RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken);

    Task ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken);
}
