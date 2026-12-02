using FluentValidation;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Application.Features.Users.Interfaces;
using TaskManager.Application.Features.Users.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Users;

/// <summary>What a signed-in user can do with their own account.</summary>
public sealed class UserService(
    IUserRepository users,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IValidator<UpdateProfileRequest> updateProfileValidator) : IUserService
{
    public async Task<UserDto> GetCurrentAsync(CancellationToken cancellationToken) =>
        UserDto.FromEntity(await GetCurrentUserAsync(cancellationToken));

    public async Task<UserDto> UpdateCurrentAsync(
        UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        await updateProfileValidator.EnsureValidAsync(request, cancellationToken);

        var user = await GetCurrentUserAsync(cancellationToken);

        user.Rename(request.FullName);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return UserDto.FromEntity(user);
    }

    private async Task<User> GetCurrentUserAsync(CancellationToken cancellationToken) =>
        await users.GetByIdAsync(currentUser.UserId, cancellationToken) ?? throw UserErrors.NotFound();
}
