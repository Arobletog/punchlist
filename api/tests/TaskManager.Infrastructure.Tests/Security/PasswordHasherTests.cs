using Shouldly;
using TaskManager.Infrastructure.Security;

namespace TaskManager.Infrastructure.Tests.Security;

public class PasswordHasherTests
{
    private readonly PasswordHasher _sut = new();

    [Fact]
    public void Hash_DoesNotContainThePlainTextPassword()
    {
        var hash = _sut.Hash("Secret123");

        hash.ShouldNotBeNullOrWhiteSpace();
        hash.ShouldNotContain("Secret123");
    }

    [Fact]
    public void Hash_IsSalted_SoTheSamePasswordHashesDifferently()
    {
        _sut.Hash("Secret123").ShouldNotBe(_sut.Hash("Secret123"));
    }

    [Fact]
    public void Verify_WithCorrectPassword_ReturnsTrue()
    {
        var hash = _sut.Hash("Secret123");

        _sut.Verify(hash, "Secret123").ShouldBeTrue();
    }

    [Theory]
    [InlineData("secret123")]
    [InlineData("Secret1234")]
    [InlineData("")]
    public void Verify_WithWrongPassword_ReturnsFalse(string attempt)
    {
        var hash = _sut.Hash("Secret123");

        _sut.Verify(hash, attempt).ShouldBeFalse();
    }

    [Fact]
    public void Verify_WithMalformedHash_ReturnsFalse()
    {
        _sut.Verify("not a valid hash", "Secret123").ShouldBeFalse();
    }
}
