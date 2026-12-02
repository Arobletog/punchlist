using TaskManager.Application.Features.Users.Models;

namespace TaskManager.Application.Features.Users.Interfaces;

/// <summary>Use cases a signed-in user performs on their own account.</summary>
public interface IUserService
{
    Task<UserDto> GetCurrentAsync(CancellationToken cancellationToken);

    Task<UserDto> UpdateCurrentAsync(UpdateProfileRequest request, CancellationToken cancellationToken);
}
