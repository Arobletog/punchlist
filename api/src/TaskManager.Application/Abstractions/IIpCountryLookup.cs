using System.Net;

namespace TaskManager.Application.Abstractions;

/// <summary>Finds the country an IP address is registered in, when a database for that is available.</summary>
public interface IIpCountryLookup
{
    /// <returns>An ISO 3166-1 alpha-2 code, or null when the country is not known.</returns>
    string? FindCountryCode(IPAddress address);
}
