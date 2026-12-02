namespace TaskManager.Domain.Entities;

/// <summary>
/// Where an action came from: the network address and the software that made the request.
/// Every part is optional, because not every action comes from a browser (seeding, background work).
/// </summary>
/// <param name="IpAddress">The caller's address, after trusted proxies have been accounted for.</param>
/// <param name="UserAgent">The raw User-Agent header, kept so it can be re-read when the parser improves.</param>
/// <param name="Browser">For example "Chrome 131".</param>
/// <param name="OperatingSystem">For example "Windows 10/11".</param>
/// <param name="DeviceType">Desktop, Mobile, Tablet, Bot or Other.</param>
/// <param name="CountryCode">ISO 3166-1 alpha-2, upper case, when it could be determined.</param>
public sealed record ActivityClient(
    string? IpAddress,
    string? UserAgent,
    string? Browser,
    string? OperatingSystem,
    string? DeviceType,
    string? CountryCode)
{
    public static readonly ActivityClient Unknown = new(null, null, null, null, null, null);
}
