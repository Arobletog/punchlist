namespace TaskManager.Application.Exceptions;

/// <summary>The record does not exist, or the caller is not allowed to know that it does. 404.</summary>
public sealed class NotFoundException(string code, string message) : AppException(code, message);
