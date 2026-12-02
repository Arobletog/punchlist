using TaskManager.Application.Features.Users.Models;

namespace TaskManager.Application.Features.Auth.Models;

public sealed record AuthResponse(string AccessToken, DateTime ExpiresAtUtc, UserDto User);
