using TaskManager.Domain.Enums;

namespace TaskManager.Application.Features.Users.Models;

public sealed record CreateUserRequest(string Email, string FullName, string Password, UserRole Role);
