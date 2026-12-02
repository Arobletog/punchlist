namespace TaskManager.Application.Exceptions;

/// <summary>The caller could not be identified, for example wrong credentials. 401.</summary>
public sealed class UnauthorizedException(string code, string message) : AppException(code, message);
