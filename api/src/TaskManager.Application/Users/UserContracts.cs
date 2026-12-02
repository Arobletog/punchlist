using TaskManager.Domain.Enums;

namespace TaskManager.Application.Users;

/// <summary>What a user may change about their own account.</summary>
public sealed record UpdateProfileRequest(string FullName);

public sealed record CreateUserRequest(string Email, string FullName, string Password, UserRole Role);

/// <param name="Password">Null or empty keeps the current password.</param>
public sealed record UpdateUserRequest(string Email, string FullName, UserRole Role, string? Password);

/// <summary>An uploaded photo. Its real format is detected from the content, never trusted from the client.</summary>
public sealed record PhotoUpload(Stream Content, long Length);
