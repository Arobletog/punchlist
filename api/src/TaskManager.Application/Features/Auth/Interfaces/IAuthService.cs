using TaskManager.Application.Features.Auth.Models;
using TaskManager.Application.Features.Users.Models;

namespace TaskManager.Application.Features.Auth.Interfaces;

public interface IAuthService
{
    /// <summary>Creates an account that cannot sign in yet and emails the confirmation link.</summary>
    Task<UserDto> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken);

    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken cancellationToken);

    Task ResendConfirmationAsync(ResendConfirmationRequest request, CancellationToken cancellationToken);
}
