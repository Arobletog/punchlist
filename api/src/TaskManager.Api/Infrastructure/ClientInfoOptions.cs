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
    /// Set it only when the API can be reached through that proxy alone: the header is read as sent, so
    /// a caller who reaches the API directly could claim any country.
    /// </summary>
    public string? CountryHeader { get; init; }
}
