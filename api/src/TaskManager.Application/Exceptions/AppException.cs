namespace TaskManager.Application.Exceptions;

/// <summary>
/// An expected failure of a use case. The API turns each kind into a status code in one place
/// (<c>GlobalExceptionHandler</c>); <see cref="Code"/> is a stable name clients can react to.
/// </summary>
public abstract class AppException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
