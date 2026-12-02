using FluentValidation;
using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Application.Features.Auth.Interfaces;
using TaskManager.Application.Features.Users.Interfaces;
using TaskManager.Application.Features.Users.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Users;

/// <summary>
/// User administration. The controller already requires the Admin role; the check is repeated here
/// because who may manage users is a business rule, and it must hold for any caller of this service.
/// </summary>
public sealed class UserManagementService(
    IUserRepository users,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IPasswordHasher passwordHasher,
    IEmailConfirmationFlow emailConfirmation,
    IFileStorage fileStorage,
    IValidator<CreateUserRequest> createValidator,
    IValidator<UpdateUserRequest> updateValidator,
    ILogger<UserManagementService> logger) : IUserManagementService
{
    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken)
    {
        EnsureAdmin();

        var all = await users.ListAsync(cancellationToken);

        return all.Select(UserDto.FromEntity).ToList();
    }

    public async Task<UserDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        EnsureAdmin();

        return UserDto.FromEntity(await GetUserAsync(id, cancellationToken));
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        EnsureAdmin();
        await createValidator.EnsureValidAsync(request, cancellationToken);

        var email = User.NormalizeEmail(request.Email);

        if (await users.ExistsByEmailAsync(email, cancellationToken))
        {
            throw UserErrors.EmailTaken();
        }

        var user = User.Create(email, request.FullName, passwordHasher.Hash(request.Password), request.Role);

        // An account created by an administrator follows the same rule as a self-registered one:
        // nobody signs in until the owner of the mailbox has confirmed it.
        var token = emailConfirmation.IssueToken(user);

        users.Add(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // The account is saved; a client that disconnects now must not cancel the email.
        await emailConfirmation.SendAsync(user, token, CancellationToken.None);

        return UserDto.FromEntity(user);
    }

    public async Task<UserDto> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        EnsureAdmin();
        await updateValidator.EnsureValidAsync(request, cancellationToken);

        var user = await GetUserAsync(id, cancellationToken);
        var email = User.NormalizeEmail(request.Email);

        EnsureAdministratorKeepsAccess(user, request, email);

        if (email != user.Email && await users.ExistsByEmailAsync(email, cancellationToken))
        {
            throw UserErrors.EmailTaken();
        }

        user.Rename(request.FullName);
        user.ChangeRole(request.Role);

        if (!string.IsNullOrEmpty(request.Password))
        {
            user.ChangePassword(passwordHasher.Hash(request.Password));
        }

        // A new address is unproven, so it goes through confirmation again.
        var confirmationToken = user.ChangeEmail(email) ? emailConfirmation.IssueToken(user) : null;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (confirmationToken is not null)
        {
            await emailConfirmation.SendAsync(user, confirmationToken, CancellationToken.None);
        }

        return UserDto.FromEntity(user);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        EnsureAdmin();

        if (id == currentUser.UserId)
        {
            throw UserErrors.CannotDeleteSelf();
        }

        var user = await GetUserAsync(id, cancellationToken);

        users.Remove(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (user.PhotoKey is not null)
        {
            await DeletePhotoAsync(user.PhotoKey);
        }
    }

    private void EnsureAdmin()
    {
        if (!currentUser.IsAdmin)
        {
            throw UserErrors.AdminRequired();
        }
    }

    /// <summary>
    /// An administrator cannot demote themselves, nor change their own email: a new address has to be
    /// confirmed before signing in again, so a typo would lock them out. Together with "cannot delete
    /// yourself", this guarantees there is always at least one administrator who can sign in.
    /// </summary>
    private void EnsureAdministratorKeepsAccess(User user, UpdateUserRequest request, string email)
    {
        if (user.Id != currentUser.UserId)
        {
            return;
        }

        if (request.Role != user.Role)
        {
            throw UserErrors.CannotChangeOwnRole();
        }

        if (email != user.Email)
        {
            throw UserErrors.CannotChangeOwnEmail();
        }
    }

    private async Task<User> GetUserAsync(Guid id, CancellationToken cancellationToken) =>
        await users.GetByIdAsync(id, cancellationToken) ?? throw UserErrors.NotFound();

    /// <summary>
    /// The user is already gone, so a storage failure must not fail the request: an orphaned file is
    /// only wasted space, and it is logged so it can be cleaned up.
    /// </summary>
    private async Task DeletePhotoAsync(string photoKey)
    {
        try
        {
            await fileStorage.DeleteAsync(photoKey, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Could not delete the photo {PhotoKey} of a deleted user.", photoKey);
        }
    }
}
