using System.Net;
using MaxMind.GeoIP2;
using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions;

namespace TaskManager.Infrastructure.Activity;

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
