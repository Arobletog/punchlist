namespace TaskManager.Application.Abstractions;

/// <summary>What is known about the caller of the current request before any interpretation.</summary>
public sealed record ClientInfo(string? IpAddress, string? UserAgent, string? CountryCode)
{
    /// <summary>No request: seeding, a background job, a test.</summary>
    public static readonly ClientInfo None = new(null, null, null);
}
