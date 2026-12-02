namespace TaskManager.Application.Features.Auth.Models;

public sealed record ConfirmEmailRequest(Guid UserId, string Token);
