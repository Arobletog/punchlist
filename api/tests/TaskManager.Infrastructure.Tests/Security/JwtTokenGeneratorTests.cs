using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;
using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;
using TaskManager.Infrastructure.Security;

namespace TaskManager.Infrastructure.Tests.Security;

public class JwtTokenGeneratorTests
{
    // Real time, because the token's lifetime is validated. Whole seconds, because that is all a JWT keeps.
    private static readonly DateTime Now = TruncateToSeconds(DateTime.UtcNow);

    private static readonly JwtOptions Options = new()
    {
        Issuer = "test-issuer",
        Audience = "test-audience",
        SigningKey = "unit-test-signing-key-with-at-least-32-chars",
        ExpirationMinutes = 30
    };

    private readonly User _user = User.Create("jane@example.com", "Jane Doe", "hashed");
    private readonly JwtTokenGenerator _sut;

    public JwtTokenGeneratorTests()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(Now);

        _sut = new JwtTokenGenerator(Microsoft.Extensions.Options.Options.Create(Options), clock);
    }

    [Fact]
    public void Generate_ReturnsTokenExpiringAfterConfiguredLifetime()
    {
        var token = _sut.Generate(_user);

        token.ExpiresAtUtc.ShouldBe(Now.AddMinutes(30));
        new JsonWebToken(token.Value).ValidTo.ShouldBe(Now.AddMinutes(30));
    }

    [Fact]
    public void Generate_IncludesUserClaimsButNeverThePasswordHash()
    {
        var jwt = new JsonWebToken(_sut.Generate(_user).Value);

        jwt.Subject.ShouldBe(_user.Id.ToString());
        jwt.GetClaim(JwtRegisteredClaimNames.Email).Value.ShouldBe("jane@example.com");
        jwt.GetClaim(JwtRegisteredClaimNames.Name).Value.ShouldBe("Jane Doe");
        jwt.Claims.ShouldNotContain(claim => claim.Value == _user.PasswordHash);
    }

    [Theory]
    [InlineData(UserRole.User, "User")]
    [InlineData(UserRole.Admin, "Admin")]
    public void Generate_IncludesTheRole_SoTheApiCanAuthorizeAdministrators(UserRole role, string expectedClaim)
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hashed", role);

        var jwt = new JsonWebToken(_sut.Generate(user).Value);

        jwt.GetClaim(JwtTokenGenerator.RoleClaimType).Value.ShouldBe(expectedClaim);
    }

    [Fact]
    public async Task Generate_ProducesTokenThatValidatesWithTheConfiguredKeyIssuerAndAudience()
    {
        var token = _sut.Generate(_user);

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Value, ValidationParameters(Options.SigningKey));

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public async Task Generate_ProducesTokenThatFailsValidationWithADifferentKey()
    {
        var token = _sut.Generate(_user);

        var result = await new JsonWebTokenHandler()
            .ValidateTokenAsync(token.Value, ValidationParameters("a-completely-different-signing-key-0123456789"));

        result.IsValid.ShouldBeFalse();
    }

    private static TokenValidationParameters ValidationParameters(string signingKey) => new()
    {
        ValidIssuer = Options.Issuer,
        ValidAudience = Options.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey))
    };

    private static DateTime TruncateToSeconds(DateTime value) =>
        new(value.Ticks - value.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
}
