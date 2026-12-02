using FluentValidation;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;

namespace TaskManager.Application.Users;

/// <summary>Use cases a signed-in user performs on their own account.</summary>
public interface IUserService
{
    Task<Result<UserDto>> GetCurrentAsync(CancellationToken cancellationToken);

    Task<Result<UserDto>> UpdateCurrentAsync(UpdateProfileRequest request, CancellationToken cancellationToken);
}

public sealed class UserService(
    IUserRepository users,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<UpdateProfileRequest> updateProfileValidator) : IUserService
{
    public async Task<Result<UserDto>> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var user = await users.GetByIdAsync(currentUser.UserId, cancellationToken);

        return user is null
            ? UserErrors.NotFound
            : UserDto.FromEntity(user);
    }

    public async Task<Result<UserDto>> UpdateCurrentAsync(
        UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (await updateProfileValidator.ValidateRequestAsync(request, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var user = await users.GetByIdAsync(currentUser.UserId, cancellationToken);

        if (user is null)
        {
            return UserErrors.NotFound;
        }

        user.Rename(request.FullName);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return UserDto.FromEntity(user);
    }
}
