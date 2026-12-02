using FluentValidation;
using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Auth;
using TaskManager.Application.Common;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Users;

/// <summary>User administration. Every use case requires the caller to be an administrator.</summary>
public interface IUserManagementService
{
    Task<Result<IReadOnlyList<UserDto>>> ListAsync(CancellationToken cancellationToken);

    Task<Result<UserDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<UserDto>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);

    Task<Result<UserDto>> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken);
}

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
    public async Task<Result<IReadOnlyList<UserDto>>> ListAsync(CancellationToken cancellationToken)
    {
        if (!currentUser.IsAdmin)
        {
            return UserErrors.AdminRequired;
        }

        var all = await users.ListAsync(cancellationToken);

        return Result<IReadOnlyList<UserDto>>.Success(all.Select(UserDto.FromEntity).ToList());
    }

    public async Task<Result<UserDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!currentUser.IsAdmin)
        {
            return UserErrors.AdminRequired;
        }

        var user = await users.GetByIdAsync(id, cancellationToken);

        return user is null ? UserErrors.NotFound : UserDto.FromEntity(user);
    }

    public async Task<Result<UserDto>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        if (!currentUser.IsAdmin)
        {
            return UserErrors.AdminRequired;
        }

        if (await createValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var email = User.NormalizeEmail(request.Email);

        if (await users.ExistsByEmailAsync(email, cancellationToken))
        {
            return UserErrors.EmailTaken;
        }

        var user = User.Create(email, request.FullName, passwordHasher.Hash(request.Password), request.Role);

        // An account created by an administrator follows the same rule as a self-registered one:
        // nobody signs in until the owner of the mailbox has confirmed it.
        var token = emailConfirmation.IssueToken(user);

        users.Add(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await emailConfirmation.SendAsync(user, token, cancellationToken);

        return UserDto.FromEntity(user);
    }

    public async Task<Result<UserDto>> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        if (!currentUser.IsAdmin)
        {
            return UserErrors.AdminRequired;
        }

        if (await updateValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var user = await users.GetByIdAsync(id, cancellationToken);

        if (user is null)
        {
            return UserErrors.NotFound;
        }

        // Together with "cannot delete yourself", this guarantees there is always at least one administrator.
        if (user.Id == currentUser.UserId && request.Role != user.Role)
        {
            return UserErrors.CannotChangeOwnRole;
        }

        var email = User.NormalizeEmail(request.Email);

        if (email != user.Email && await users.ExistsByEmailAsync(email, cancellationToken))
        {
            return UserErrors.EmailTaken;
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
            await emailConfirmation.SendAsync(user, confirmationToken, cancellationToken);
        }

        return UserDto.FromEntity(user);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!currentUser.IsAdmin)
        {
            return UserErrors.AdminRequired;
        }

        if (id == currentUser.UserId)
        {
            return UserErrors.CannotDeleteSelf;
        }

        var user = await users.GetByIdAsync(id, cancellationToken);

        if (user is null)
        {
            return UserErrors.NotFound;
        }

        users.Remove(user);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (user.PhotoKey is not null)
        {
            await DeletePhotoAsync(user.PhotoKey, cancellationToken);
        }

        return Result.Success();
    }

    /// <summary>
    /// The user is already gone, so a storage failure must not fail the request: an orphaned file is
    /// only wasted space, and it is logged so it can be cleaned up.
    /// </summary>
    private async Task DeletePhotoAsync(string photoKey, CancellationToken cancellationToken)
    {
        try
        {
            await fileStorage.DeleteAsync(photoKey, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Could not delete the photo {PhotoKey} of a deleted user.", photoKey);
        }
    }
}
