using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using TaskManager.Api.Infrastructure;
using TaskManager.Application.Abstractions;

namespace TaskManager.Api.Tests.Infrastructure;

public class HttpRequestContextTests
{
    private readonly IIpCountryLookup _lookup = Substitute.For<IIpCountryLookup>();
    private readonly DefaultHttpContext _http = new();

    private ClientInfo Client(string? countryHeader = null) => new HttpRequestContext(
        new HttpContextAccessor { HttpContext = _http },
        _lookup,
        Options.Create(new ClientInfoOptions { CountryHeader = countryHeader })).Client;

    [Fact]
    public void Client_ReportsTheConnectionAddressAndTheUserAgent()
    {
        _http.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
        _http.Request.Headers.UserAgent = "Mozilla/5.0 Test";

        var client = Client();

        client.IpAddress.ShouldBe("203.0.113.7");
        client.UserAgent.ShouldBe("Mozilla/5.0 Test");
    }

    [Fact]
    public void Client_ShowsAnIPv4AddressAsIPv4_EvenWhenItArrivedOverADualStackSocket()
    {
        _http.Connection.RemoteIpAddress = IPAddress.Parse("::ffff:203.0.113.7");

        Client().IpAddress.ShouldBe("203.0.113.7");
    }

    [Fact]
    public void Client_WithoutARequest_IsEmpty()
    {
        var context = new HttpRequestContext(
            new HttpContextAccessor(), _lookup, Options.Create(new ClientInfoOptions()));

        context.Client.ShouldBe(ClientInfo.None);
    }

    [Fact]
    public void Client_WithoutAUserAgentHeader_HasNoUserAgent()
    {
        Client().UserAgent.ShouldBeNull();
    }

    [Fact]
    public void Country_ComesFromTheDatabase_ForAPublicAddress()
    {
        var address = IPAddress.Parse("203.0.113.7");
        _http.Connection.RemoteIpAddress = address;
        _lookup.FindCountryCode(address).Returns("CR");

        Client().CountryCode.ShouldBe("CR");
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("10.1.2.3")]
    [InlineData("172.16.0.9")]
    [InlineData("172.31.255.1")]
    [InlineData("192.168.1.20")]
    [InlineData("169.254.10.10")]
    [InlineData("fe80::1")]
    [InlineData("fd12:3456::1")]
    public void Country_IsNotLookedUp_ForAddressesThatBelongToNoCountry(string address)
    {
        _http.Connection.RemoteIpAddress = IPAddress.Parse(address);

        Client().CountryCode.ShouldBeNull();

        _lookup.DidNotReceiveWithAnyArgs().FindCountryCode(default!);
    }

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("172.32.0.1")]
    [InlineData("192.169.0.1")]
    [InlineData("2001:4860:4860::8888")]
    public void PublicAddresses_AreRecognisedAsPublic(string address)
    {
        HttpRequestContext.IsPublic(IPAddress.Parse(address)).ShouldBeTrue();
    }

    [Fact]
    public void Country_FromTheProxyHeader_WinsOverTheDatabase_WhenAHeaderIsConfigured()
    {
        _http.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
        _http.Request.Headers["CF-IPCountry"] = "us";
        _lookup.FindCountryCode(Arg.Any<IPAddress>()).Returns("CR");

        Client(countryHeader: "CF-IPCountry").CountryCode.ShouldBe("US");
    }

    [Fact]
    public void Country_Header_IsIgnored_UnlessItWasConfigured()
    {
        _http.Request.Headers["CF-IPCountry"] = "US";

        Client().CountryCode.ShouldBeNull();
    }

    [Theory]
    [InlineData("XX")]
    [InlineData("T1")]
    [InlineData("USA")]
    [InlineData("")]
    public void Country_Header_WithAPlaceholderOrNonsense_FallsBackToTheDatabase(string header)
    {
        var address = IPAddress.Parse("203.0.113.7");
        _http.Connection.RemoteIpAddress = address;
        _http.Request.Headers["CF-IPCountry"] = header;
        _lookup.FindCountryCode(address).Returns("CR");

        Client(countryHeader: "CF-IPCountry").CountryCode.ShouldBe("CR");
    }
}
