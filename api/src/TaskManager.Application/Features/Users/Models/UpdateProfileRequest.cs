namespace TaskManager.Application.Features.Users.Models;

/// <summary>What a user may change about their own account.</summary>
public sealed record UpdateProfileRequest(string FullName);
