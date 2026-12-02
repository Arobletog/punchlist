namespace TaskManager.Application.Exceptions;

/// <summary>The caller is known but not allowed to do this. 403.</summary>
public sealed class ForbiddenException(string code, string message) : AppException(code, message);
