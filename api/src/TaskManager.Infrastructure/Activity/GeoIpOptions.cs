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
