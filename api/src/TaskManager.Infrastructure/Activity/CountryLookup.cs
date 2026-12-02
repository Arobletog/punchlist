using System.Net;
using MaxMind.GeoIP2;
using Microsoft.Extensions.Logging;
using TaskManager.Application.Activity;

namespace TaskManager.Infrastructure.Activity;

public sealed class GeoIpOptions
{
    public const string SectionName = "GeoIp";

    /// <summary>
    /// Path of a MaxMind country database (GeoLite2-Country.mmdb or GeoIP2-Country.mmdb). Optional:
    /// without it, countries are only known when a proxy in front of the API supplies them.
    /// </summary>
    public string? DatabasePath { get; init; }
}

/// <summary>Used when no database is configured: the country is simply unknown.</summary>
internal sealed class NoCountryLookup : IIpCountryLookup
{
    public string? FindCountryCode(IPAddress address) => null;
}

/// <summary>Looks countries up in a local MaxMind database file. No address ever leaves the server.</summary>
internal sealed class MaxMindCountryLookup(DatabaseReader reader, ILogger<MaxMindCountryLookup> logger)
    : IIpCountryLookup, IDisposable
{
    public string? FindCountryCode(IPAddress address)
    {
        try
        {
            return reader.TryCountry(address, out var response) ? response?.Country.IsoCode : null;
        }
        catch (Exception exception)
        {
            // Knowing the country is a nicety. It must never be the reason a request fails.
            logger.LogWarning(exception, "The country lookup failed.");
            return null;
        }
    }

    public void Dispose() => reader.Dispose();
}
