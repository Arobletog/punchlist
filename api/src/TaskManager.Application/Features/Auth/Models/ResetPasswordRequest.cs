namespace TaskManager.Application.Features.Auth.Models;

public sealed record ResetPasswordRequest(Guid UserId, string Token, string NewPassword);
