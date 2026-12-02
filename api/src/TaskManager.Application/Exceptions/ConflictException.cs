namespace TaskManager.Application.Exceptions;

/// <summary>The request is well formed but clashes with the current state. 409.</summary>
public sealed class ConflictException(string code, string message) : AppException(code, message);
