namespace TaskManager.Application.Abstractions;

/// <summary>
/// The authenticated user making the current request.
/// </summary>
public interface ICurrentUser
{
    /// <summary>Id of the signed-in user. Throws when the request is anonymous.</summary>
    Guid UserId { get; }

    /// <summary>Id of the signed-in user, or null when the request is anonymous (or there is no request).</summary>
    Guid? UserIdOrNull { get; }

    /// <summary>Email of the signed-in user, or null when the request is anonymous.</summary>
    string? Email { get; }

    bool IsAdmin { get; }
}
