using FluentValidation;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Application.Features.Activity;
using TaskManager.Application.Features.Auth.Interfaces;
using TaskManager.Application.Features.Auth.Models;
using TaskManager.Application.Features.Users.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Auth;

public sealed class AuthService(
    IUserRepository users,
    IActivityLogRepository activityLog,
    IRequestContext requestContext,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator tokenGenerator,
    ISecureTokenGenerator confirmationTokens,
    IEmailConfirmationFlow emailConfirmation,
    IDateTimeProvider clock,
    IValidator<RegisterRequest> registerValidator,
    IValidator<LoginRequest> loginValidator,
    IValidator<ConfirmEmailRequest> confirmEmailValidator,
    IValidator<ResendConfirmationRequest> resendValidator) : IAuthService
{
    public async Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        await registerValidator.EnsureValidAsync(request, cancellationToken);

        var email = User.NormalizeEmail(request.Email);

        if (await users.ExistsByEmailAsync(email, cancellationToken))
        {
            throw AuthErrors.EmailAlreadyRegistered();
        }

        var user = User.Create(email, request.FullName, passwordHasher.Hash(request.Password));
        var token = emailConfirmation.IssueToken(user);

        users.Add(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await emailConfirmation.SendAsync(user, token, CancellationToken.None);

        return UserDto.FromEntity(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        await loginValidator.EnsureValidAsync(request, cancellationToken);

        var user = await users.GetByEmailAsync(User.NormalizeEmail(request.Email), cancellationToken);

        // Same error for "unknown email" and "wrong password" so the API does not reveal which emails exist.
        if (user is null)
        {
            // Costs about as much as verifying a password, so the response time does not give it away either.
            passwordHasher.Hash(request.Password);

            throw AuthErrors.InvalidCredentials();
        }

        if (!passwordHasher.Verify(user.PasswordHash, request.Password))
        {
            throw AuthErrors.InvalidCredentials();
        }

        // Checked after the password on purpose: only the account's owner learns that it is unconfirmed.
        if (!user.IsEmailConfirmed)
        {
            throw AuthErrors.EmailNotConfirmed();
        }

        var token = tokenGenerator.Generate(user);

        // Data changes are logged automatically when they are saved; a sign-in changes nothing, so it is logged here.
        activityLog.Add(ActivityLogEntry.SignedIn(
            user.Id, user.Email, clock.UtcNow, ActivityClients.Describe(requestContext.Client)));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new AuthResponse(token.Value, token.ExpiresAtUtc, UserDto.FromEntity(user));
    }

    public async Task ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken)
    {
        await confirmEmailValidator.EnsureValidAsync(request, cancellationToken);

        var user = await users.GetByIdAsync(request.UserId, cancellationToken);

        // One answer for "no such user", "wrong token" and "expired token". An address that is already
        // confirmed succeeds whatever the token, so opening the link twice is harmless.
        if (user is null || !user.ConfirmEmail(confirmationTokens.Hash(request.Token), clock.UtcNow))
        {
            throw AuthErrors.InvalidConfirmationLink();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task ResendConfirmationAsync(
        ResendConfirmationRequest request,
        CancellationToken cancellationToken)
    {
        await resendValidator.EnsureValidAsync(request, cancellationToken);

        var user = await users.GetByEmailAsync(User.NormalizeEmail(request.Email), cancellationToken);

        // Always succeeds, whether or not an email is sent, so the endpoint cannot be used to find accounts.
        if (user is null || user.IsEmailConfirmed)
        {
            return;
        }

        var token = emailConfirmation.IssueToken(user);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await emailConfirmation.SendAsync(user, token, CancellationToken.None);
    }
}
