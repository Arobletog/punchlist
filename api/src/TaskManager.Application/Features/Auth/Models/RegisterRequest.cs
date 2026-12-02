namespace TaskManager.Application.Features.Auth.Models;

public sealed record RegisterRequest(string Email, string FullName, string Password);
