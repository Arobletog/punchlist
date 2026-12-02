using FluentValidation;
using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Auth;

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(Guid UserId, string Token, string NewPassword);

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().MaximumLength(User.EmailMaxLength);
    }
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(request => request.UserId).NotEmpty();
        RuleFor(request => request.Token).NotEmpty().MaximumLength(200);
        RuleFor(request => request.NewPassword).StrongPassword();
    }
}

/// <summary>"I forgot my password": email a single-use link, then let its holder choose a new password.</summary>
public interface IPasswordResetService
{
    /// <summary>
    /// Emails a reset link when the address belongs to an account. Answers the same either way,
    /// so it cannot be used to find out which addresses are registered.
    /// </summary>
    Task<Result> RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken);

    Task<Result> ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken);
}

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

    public async Task<Result> RequestAsync(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        if (await forgotValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var user = await users.GetByEmailAsync(User.NormalizeEmail(request.Email), cancellationToken);

        if (user is null)
        {
            return Result.Success();
        }

        var token = tokens.Generate();

        user.IssuePasswordResetToken(token.Hash, clock.UtcNow.Add(TokenLifetime));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            await emailSender.SendPasswordResetAsync(user, token.Value, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Reporting the failure would reveal that the account exists. The user can simply ask again.
            logger.LogError(exception, "Could not send the password reset email for user {UserId}.", user.Id);
        }

        return Result.Success();
    }

    public async Task<Result> ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        if (await resetValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var user = await users.GetByIdAsync(request.UserId, cancellationToken);

        // One answer for "no such user", "wrong token", "used token" and "expired token".
        if (user is null ||
            !user.ResetPassword(tokens.Hash(request.Token), passwordHasher.Hash(request.NewPassword), clock.UtcNow))
        {
            return PasswordResetErrors.InvalidLink;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public static class PasswordResetErrors
{
    public static readonly Error InvalidLink = Error.Validation(
        nameof(ResetPasswordRequest.Token),
        "This password reset link is invalid or has expired. Request a new one.");
}
