namespace TaskManager.Application.Abstractions;

/// <summary>A single-use secret sent by email, and the hash that is stored instead of it.</summary>
public sealed record SecureToken(string Value, string Hash);
