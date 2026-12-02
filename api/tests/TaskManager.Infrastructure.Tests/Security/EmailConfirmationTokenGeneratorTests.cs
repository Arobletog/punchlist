using Shouldly;
using TaskManager.Infrastructure.Security;

namespace TaskManager.Infrastructure.Tests.Security;

public class EmailConfirmationTokenGeneratorTests
{
    private readonly EmailConfirmationTokenGenerator _sut = new();

    [Fact]
    public void Generate_ReturnsADifferentTokenEveryTime()
    {
        var tokens = Enumerable.Range(0, 50).Select(_ => _sut.Generate().Value).ToList();

        tokens.Distinct().Count().ShouldBe(50);
    }

    [Fact]
    public void Generate_ReturnsAUrlSafeTokenWith256BitsOfEntropy()
    {
        var token = _sut.Generate().Value;

        // 32 bytes in unpadded base64url are 43 characters.
        token.Length.ShouldBe(43);
        token.ShouldMatch("^[A-Za-z0-9_-]+$");
    }

    [Fact]
    public void Generate_ReturnsTheHashThatHashComputesForTheToken()
    {
        var token = _sut.Generate();

        _sut.Hash(token.Value).ShouldBe(token.Hash);
        token.Hash.ShouldNotBe(token.Value);
    }

    [Fact]
    public void Hash_IsDeterministic_AndFitsTheDatabaseColumn()
    {
        var hash = _sut.Hash("some-token");

        hash.ShouldBe(_sut.Hash("some-token"));
        hash.ShouldNotBe(_sut.Hash("another-token"));
        hash.Length.ShouldBe(64);
    }
}
