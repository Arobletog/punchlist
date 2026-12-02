using FluentValidation;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Activity;
using TaskManager.Application.Common;
using TaskManager.Application.Users;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Auth;

public interface IAuthService
{
    /// <summary>Creates an account that cannot sign in yet and emails the confirmation link.</summary>
    Task<Result<UserDto>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task<Result> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken);

    Task<Result> ResendConfirmationAsync(ResendConfirmationRequest request, CancellationToken cancellationToken);
}

public sealed class AuthService(
    IUserRepository users,
    IActivityLogRepository activityLog,
    IRequestContext requestContext,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator tokenGenerator,
    IEmailConfirmationTokenGenerator confirmationTokens,
    IEmailConfirmationFlow emailConfirmation,
    IDateTimeProvider clock,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator,
    IValidator<ConfirmEmailRequest> confirmEmailValidator,
    IValidator<ResendConfirmationRequest> resendValidator) : IAuthService
{
    public async Task<Result<UserDto>> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        if (await registerValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var email = User.NormalizeEmail(request.Email);

        if (await users.ExistsByEmailAsync(email, cancellationToken))
        {
            return AuthErrors.EmailAlreadyRegistered;
        }

        var user = User.Create(email, request.FullName, passwordHasher.Hash(request.Password));
        var token = emailConfirmation.IssueToken(user);

        users.Add(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await emailConfirmation.SendAsync(user, token, cancellationToken);

        return UserDto.FromEntity(user);
    }

    public async Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        if (await loginValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var user = await users.GetByEmailAsync(User.NormalizeEmail(request.Email), cancellationToken);

        // Same error for "unknown email" and "wrong password" so the API does not reveal which emails exist.
        if (user is null || !passwordHasher.Verify(user.PasswordHash, request.Password))
        {
            return AuthErrors.InvalidCredentials;
        }

        // Checked after the password on purpose: only the account's owner learns that it is unconfirmed.
        if (!user.IsEmailConfirmed)
        {
            return AuthErrors.EmailNotConfirmed;
        }

        var token = tokenGenerator.Generate(user);

        // Data changes are logged automatically when they are saved; a sign-in changes nothing, so it is logged here.
        activityLog.Add(ActivityLogEntry.SignedIn(
            user.Id, user.Email, clock.UtcNow, ActivityClients.Describe(requestContext.Client)));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new AuthResponse(token.Value, token.ExpiresAtUtc, UserDto.FromEntity(user));
    }

    public async Task<Result> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken)
    {
        if (await confirmEmailValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var user = await users.GetByIdAsync(request.UserId, cancellationToken);

        // One answer for "no such user", "wrong token" and "expired token": nothing to learn by guessing.
        if (user is null || !user.ConfirmEmail(confirmationTokens.Hash(request.Token), clock.UtcNow))
        {
            return AuthErrors.InvalidConfirmationLink;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    public async Task<Result> ResendConfirmationAsync(
        ResendConfirmationRequest request,
        CancellationToken cancellationToken)
    {
        if (await resendValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var user = await users.GetByEmailAsync(User.NormalizeEmail(request.Email), cancellationToken);

        // Always succeeds, whether or not an email is sent, so the endpoint cannot be used to find accounts.
        if (user is null || user.IsEmailConfirmed)
        {
            return Result.Success();
        }

        var token = emailConfirmation.IssueToken(user);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await emailConfirmation.SendAsync(user, token, cancellationToken);

        return Result.Success();
    }
}

public static class AuthErrors
{
    public static readonly Error EmailAlreadyRegistered =
        Error.Conflict("auth.email_taken", "An account with this email already exists.");

    public static readonly Error InvalidCredentials =
        Error.Unauthorized("auth.invalid_credentials", "Invalid email or password.");

    public static readonly Error EmailNotConfirmed = Error.Forbidden(
        "auth.email_not_confirmed",
        "Confirm your email address before signing in. Check your inbox for the confirmation link.");

    public static readonly Error InvalidConfirmationLink = Error.Validation(
        nameof(ConfirmEmailRequest.Token),
        "This confirmation link is invalid or has expired. Request a new one.");
}
