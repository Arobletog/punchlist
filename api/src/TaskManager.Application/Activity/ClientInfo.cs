using System.Net;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Activity;

/// <summary>What is known about the caller of the current request before any interpretation.</summary>
public sealed record ClientInfo(string? IpAddress, string? UserAgent, string? CountryCode)
{
    /// <summary>No request: seeding, a background job, a test.</summary>
    public static readonly ClientInfo None = new(null, null, null);
}

/// <summary>Where the current request comes from. Implemented by the host (the web API).</summary>
public interface IRequestContext
{
    ClientInfo Client { get; }
}

/// <summary>Finds the country an IP address is registered in, when a database for that is available.</summary>
public interface IIpCountryLookup
{
    /// <returns>An ISO 3166-1 alpha-2 code, or null when the country is not known.</returns>
    string? FindCountryCode(IPAddress address);
}

public static class ActivityClients
{
    /// <summary>Turns the raw facts about a request into what the activity log stores.</summary>
    public static ActivityClient Describe(ClientInfo client)
    {
        var agent = UserAgentParser.Parse(client.UserAgent);

        return new ActivityClient(
            client.IpAddress,
            client.UserAgent,
            agent.Browser,
            agent.OperatingSystem,
            agent.DeviceType,
            client.CountryCode);
    }
}
