using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Features.Activity;
using TaskManager.Application.Features.Activity.Models;

namespace TaskManager.Application.Tests.Features.Activity;

public class UserAgentParserTests
{
    private const string ChromeWindows =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    [Theory]
    [InlineData(ChromeWindows, "Chrome 131", "Windows 10/11", "Desktop")]
    [InlineData(ChromeWindows + " Edg/131.0.2903.86", "Edge 131", "Windows 10/11", "Desktop")]
    [InlineData(ChromeWindows + " OPR/115.0.0.0", "Opera 115", "Windows 10/11", "Desktop")]
    [InlineData(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:133.0) Gecko/20100101 Firefox/133.0",
        "Firefox 133", "Windows 10/11", "Desktop")]
    [InlineData(
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Safari/605.1.15",
        "Safari 18", "macOS", "Desktop")]
    [InlineData(
        "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36",
        "Chrome 130", "Linux", "Desktop")]
    [InlineData(
        "Mozilla/5.0 (iPhone; CPU iPhone OS 17_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.5 Mobile/15E148 Safari/604.1",
        "Safari 17", "iOS 17", "Mobile")]
    [InlineData(
        "Mozilla/5.0 (iPhone; CPU iPhone OS 17_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/131.0.6778.73 Mobile/15E148 Safari/604.1",
        "Chrome 131", "iOS 17", "Mobile")]
    [InlineData(
        "Mozilla/5.0 (iPad; CPU OS 17_5 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.5 Mobile/15E148 Safari/604.1",
        "Safari 17", "iPadOS 17", "Tablet")]
    [InlineData(
        "Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36",
        "Chrome 131", "Android 14", "Mobile")]
    [InlineData(
        "Mozilla/5.0 (Linux; Android 13; SM-X710) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
        "Chrome 131", "Android 13", "Tablet")]
    [InlineData(
        "Mozilla/5.0 (Linux; Android 14; SM-S921B) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/26.0 Chrome/122.0.0.0 Mobile Safari/537.36",
        "Samsung Internet 26", "Android 14", "Mobile")]
    [InlineData(
        "Mozilla/5.0 (X11; CrOS x86_64 14541.0.0) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
        "Chrome 131", "ChromeOS", "Desktop")]
    public void Parse_RecognisesTheCommonBrowsers(string userAgent, string browser, string operatingSystem, string device)
    {
        UserAgentParser.Parse(userAgent).ShouldBe(new UserAgentInfo(browser, operatingSystem, device));
    }

    [Theory]
    [InlineData("curl/8.9.1", "curl 8")]
    [InlineData("PostmanRuntime/7.43.0", "Postman 7")]
    public void Parse_DescribesApiClientsAsOther_NotAsSomeonesComputer(string userAgent, string browser)
    {
        UserAgentParser.Parse(userAgent).ShouldBe(new UserAgentInfo(browser, null, "Other"));
    }

    [Fact]
    public void Parse_RecognisesCrawlers()
    {
        var info = UserAgentParser.Parse("Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)");

        info.DeviceType.ShouldBe("Bot");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Parse_WithoutAUserAgent_SaysNothing(string? userAgent)
    {
        UserAgentParser.Parse(userAgent).ShouldBe(new UserAgentInfo(null, null, null));
    }

    [Fact]
    public void Parse_OfSomethingUnknown_DoesNotGuessABrowser()
    {
        var info = UserAgentParser.Parse("SomeHomemadeClient");

        info.Browser.ShouldBeNull();
        info.OperatingSystem.ShouldBeNull();
        info.DeviceType.ShouldBe("Other");
    }

    [Fact]
    public void Describe_CombinesTheRawRequestFactsWithWhatTheUserAgentSays()
    {
        var client = ActivityClients.Describe(new ClientInfo("203.0.113.7", ChromeWindows, "CR"));

        client.IpAddress.ShouldBe("203.0.113.7");
        client.UserAgent.ShouldBe(ChromeWindows);
        client.Browser.ShouldBe("Chrome 131");
        client.OperatingSystem.ShouldBe("Windows 10/11");
        client.DeviceType.ShouldBe("Desktop");
        client.CountryCode.ShouldBe("CR");
    }
}
