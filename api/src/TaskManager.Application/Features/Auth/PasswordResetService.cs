using FluentValidation;
using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Application.Features.Auth.Interfaces;
using TaskManager.Application.Features.Auth.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Auth;

public sealed class PasswordResetService(
    IUserRepository users,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ISecureTokenGenerator tokens,
    IAccountEmailSender emailSender,
    IDateTimeProvider clock,
    IValidator<ForgotPasswordRequest> forgotValidator,
    IValidator<ResetPasswordRequest> resetValidator,
    ILogger<PasswordResetService> logger) : IPasswordResetService
{
    /// <summary>Short on purpose: the link is as good as the password until it is used or expires.</summary>
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(1);

    public async Task RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await forgotValidator.EnsureValidAsync(request, cancellationToken);

        var user = await users.GetByEmailAsync(User.NormalizeEmail(request.Email), cancellationToken);

        if (user is null)
        {
            return;
        }

        var token = tokens.Generate();

        user.IssuePasswordResetToken(token.Hash, clock.UtcNow.Add(TokenLifetime));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            // The token is saved; a client that disconnects now must not cancel the email.
            await emailSender.SendPasswordResetAsync(user, token.Value, CancellationToken.None);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Reporting the failure would reveal that the account exists. The user can simply ask again.
            logger.LogError(exception, "Could not send the password reset email for user {UserId}.", user.Id);
        }
    }

    public async Task ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await resetValidator.EnsureValidAsync(request, cancellationToken);

        var user = await users.GetByIdAsync(request.UserId, cancellationToken);

        var tokenHash = tokens.Hash(request.Token);
        var now = clock.UtcNow;

        // One answer for "no such user", "wrong token", "used token" and "expired token". The token is
        // checked before the new password is hashed, so a wrong link costs the server next to nothing.
        if (user is null || !user.CanResetPasswordWith(tokenHash, now))
        {
            throw PasswordResetErrors.InvalidLink();
        }

        user.ResetPassword(tokenHash, passwordHasher.Hash(request.NewPassword), now);

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
