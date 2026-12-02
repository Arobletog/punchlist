using System.Text.RegularExpressions;

namespace TaskManager.Application.Activity;

public sealed record UserAgentInfo(string? Browser, string? OperatingSystem, string? DeviceType);

/// <summary>
/// Reads the browser, operating system and kind of device out of a User-Agent header.
/// It covers the browsers people actually use and says nothing rather than guessing about the rest.
/// The header is supplied by the client, so the result is a description, not something to trust.
/// </summary>
public static partial class UserAgentParser
{
    public const string Desktop = "Desktop";
    public const string Mobile = "Mobile";
    public const string Tablet = "Tablet";
    public const string Bot = "Bot";
    public const string Other = "Other";

    /// <summary>
    /// Order matters: nearly every browser also claims to be Safari and most claim to be Chrome,
    /// so the more specific names are tried first.
    /// </summary>
    private static readonly (string Token, string Name)[] Browsers =
    [
        ("Edg/", "Edge"),
        ("EdgA/", "Edge"),
        ("EdgiOS/", "Edge"),
        ("OPR/", "Opera"),
        ("SamsungBrowser/", "Samsung Internet"),
        ("Firefox/", "Firefox"),
        ("FxiOS/", "Firefox"),
        ("CriOS/", "Chrome"),
        ("Chrome/", "Chrome"),
        ("Version/", "Safari"),
        ("curl/", "curl"),
        ("PostmanRuntime/", "Postman")
    ];

    public static UserAgentInfo Parse(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return new UserAgentInfo(null, null, null);
        }

        var browser = FindBrowser(userAgent);
        var operatingSystem = FindOperatingSystem(userAgent);

        return new UserAgentInfo(browser, operatingSystem, FindDeviceType(userAgent, operatingSystem));
    }

    private static string? FindBrowser(string userAgent)
    {
        foreach (var (token, name) in Browsers)
        {
            var index = userAgent.IndexOf(token, StringComparison.Ordinal);

            if (index < 0 || (name == "Safari" && !userAgent.Contains("Safari/", StringComparison.Ordinal)))
            {
                continue;
            }

            var version = MajorVersion().Match(userAgent, index + token.Length);

            return version.Success && version.Index == index + token.Length ? $"{name} {version.Value}" : name;
        }

        return null;
    }

    private static string? FindOperatingSystem(string userAgent)
    {
        if (userAgent.Contains("Windows NT 10.0", StringComparison.Ordinal))
        {
            // Windows 11 still reports itself as "NT 10.0", so the two cannot be told apart here.
            return "Windows 10/11";
        }

        if (userAgent.Contains("Windows", StringComparison.Ordinal))
        {
            return "Windows";
        }

        if (Android().Match(userAgent) is { Success: true } android)
        {
            return android.Groups[1].Success ? $"Android {android.Groups[1].Value}" : "Android";
        }

        if (AppleMobile().Match(userAgent) is { Success: true } apple)
        {
            var name = userAgent.Contains("iPad", StringComparison.Ordinal) ? "iPadOS" : "iOS";

            return $"{name} {apple.Groups[1].Value}";
        }

        if (userAgent.Contains("Mac OS X", StringComparison.Ordinal))
        {
            return "macOS";
        }

        if (userAgent.Contains("CrOS", StringComparison.Ordinal))
        {
            return "ChromeOS";
        }

        return userAgent.Contains("Linux", StringComparison.Ordinal) ? "Linux" : null;
    }

    private static string FindDeviceType(string userAgent, string? operatingSystem)
    {
        if (Robot().IsMatch(userAgent))
        {
            return Bot;
        }

        if (userAgent.Contains("iPad", StringComparison.Ordinal) ||
            userAgent.Contains("Tablet", StringComparison.Ordinal) ||
            (userAgent.Contains("Android", StringComparison.Ordinal) &&
             !userAgent.Contains("Mobile", StringComparison.Ordinal)))
        {
            return Tablet;
        }

        if (userAgent.Contains("Mobi", StringComparison.Ordinal) ||
            userAgent.Contains("iPhone", StringComparison.Ordinal) ||
            userAgent.Contains("Android", StringComparison.Ordinal))
        {
            return Mobile;
        }

        // Without a recognisable operating system it is a script or an API client, not a person's computer.
        return operatingSystem is null ? Other : Desktop;
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex MajorVersion();

    [GeneratedRegex(@"Android(?: (\d+))?")]
    private static partial Regex Android();

    [GeneratedRegex(@"(?:iPhone OS|CPU OS) (\d+)")]
    private static partial Regex AppleMobile();

    [GeneratedRegex("bot|crawl|spider|slurp", RegexOptions.IgnoreCase)]
    private static partial Regex Robot();
}
