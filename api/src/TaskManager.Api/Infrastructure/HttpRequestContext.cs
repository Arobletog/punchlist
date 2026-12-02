using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using TaskManager.Application.Activity;

namespace TaskManager.Api.Infrastructure;

public sealed class ClientInfoOptions
{
    public const string SectionName = "ClientInfo";

    /// <summary>
    /// Addresses of the reverse proxies or load balancers in front of the API. Only they are believed
    /// when they say who the real caller is (X-Forwarded-For). Anyone else sending that header is
    /// ignored, otherwise a caller could put any address they like in the log.
    /// </summary>
    public string[] KnownProxies { get; init; } = [];

    /// <summary>The same, as network ranges in CIDR notation, e.g. "10.0.0.0/8".</summary>
    public string[] KnownNetworks { get; init; } = [];

    /// <summary>How many proxies are chained in front of the API.</summary>
    public int ForwardLimit { get; init; } = 1;

    /// <summary>
    /// A header in which the proxy already supplies the caller's country, for example "CF-IPCountry"
    /// behind Cloudflare or "CloudFront-Viewer-Country" behind CloudFront. Leave empty when there is none.
    /// </summary>
    public string? CountryHeader { get; init; }
}

/// <summary>
/// Describes the caller of the current HTTP request. The address is already the real client's by the
/// time it gets here: the forwarded-headers middleware has replaced a trusted proxy's address with
/// the one the proxy reported.
/// </summary>
public sealed class HttpRequestContext(
    IHttpContextAccessor httpContextAccessor,
    IIpCountryLookup countryLookup,
    IOptions<ClientInfoOptions> options) : IRequestContext
{
    public ClientInfo Client
    {
        get
        {
            if (httpContextAccessor.HttpContext is not { } http)
            {
                return ClientInfo.None;
            }

            var address = Normalize(http.Connection.RemoteIpAddress);
            var userAgent = http.Request.Headers.UserAgent.ToString();

            return new ClientInfo(
                address?.ToString(),
                string.IsNullOrWhiteSpace(userAgent) ? null : userAgent,
                CountryFromProxy(http) ?? CountryFromAddress(address));
        }
    }

    private string? CountryFromProxy(HttpContext http)
    {
        if (string.IsNullOrWhiteSpace(options.Value.CountryHeader))
        {
            return null;
        }

        var value = http.Request.Headers[options.Value.CountryHeader].ToString().Trim();

        // Proxies use placeholders such as "XX" (unknown) and "T1" (Tor) where there is no country.
        return value.Length == 2 && value.All(char.IsAsciiLetter) && !value.Equals("XX", StringComparison.OrdinalIgnoreCase)
            ? value.ToUpperInvariant()
            : null;
    }

    private string? CountryFromAddress(IPAddress? address) =>
        address is not null && IsPublic(address) ? countryLookup.FindCountryCode(address) : null;

    private static IPAddress? Normalize(IPAddress? address) =>
        address is { IsIPv4MappedToIPv6: true } ? address.MapToIPv4() : address;

    /// <summary>Addresses on the machine itself or on a private network belong to no country.</summary>
    public static bool IsPublic(IPAddress address)
    {
        if (IPAddress.IsLoopback(address))
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return !(address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6UniqueLocal);
        }

        var bytes = address.GetAddressBytes();

        return bytes[0] switch
        {
            10 => false,
            172 when bytes[1] is >= 16 and <= 31 => false,
            192 when bytes[1] == 168 => false,
            169 when bytes[1] == 254 => false,
            _ => true
        };
    }
}
