using System.Net;
using TaskManager.Application.Abstractions;

namespace TaskManager.Infrastructure.Activity;

/// <summary>Used when no database is configured: the country is simply unknown.</summary>
internal sealed class NoCountryLookup : IIpCountryLookup
{
    public string? FindCountryCode(IPAddress address) => null;
}
