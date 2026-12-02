namespace TaskManager.Application.Exceptions;

/// <summary>The request cannot be processed as sent, and no single field is to blame. 400.</summary>
public sealed class BadRequestException(string code, string message) : AppException(code, message);
