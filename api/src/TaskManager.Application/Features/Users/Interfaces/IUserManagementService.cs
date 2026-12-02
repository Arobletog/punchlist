using TaskManager.Application.Features.Users.Models;

namespace TaskManager.Application.Features.Users.Interfaces;

/// <summary>User administration. Every use case requires the caller to be an administrator.</summary>
public interface IUserManagementService
{
    Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken);

    Task<UserDto> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);

    Task<UserDto> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
