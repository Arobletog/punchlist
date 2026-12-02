using TaskManager.Domain.Enums;

namespace TaskManager.Application.Features.Users.Models;

/// <param name="Password">Null or empty keeps the current password.</param>
public sealed record UpdateUserRequest(string Email, string FullName, UserRole Role, string? Password);
