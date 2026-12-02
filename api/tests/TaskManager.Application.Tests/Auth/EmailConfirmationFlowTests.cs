using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Auth;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Tests.Auth;

public class EmailConfirmationFlowTests
{
    private static readonly DateTime Now = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    private readonly IEmailConfirmationTokenGenerator _tokens = Substitute.For<IEmailConfirmationTokenGenerator>();
    private readonly IAccountEmailSender _emailSender = Substitute.For<IAccountEmailSender>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly User _user = User.Create("jane@example.com", "Jane Doe", "hashed");
    private readonly EmailConfirmationFlow _sut;

    public EmailConfirmationFlowTests()
    {
        _clock.UtcNow.Returns(Now);
        _tokens.Generate().Returns(new EmailConfirmationToken("secret", "secret-hash"));

        _sut = new EmailConfirmationFlow(_tokens, _emailSender, _clock, NullLogger<EmailConfirmationFlow>.Instance);
    }

    [Fact]
    public void IssueToken_ReturnsTheSecret_ButStoresOnlyItsHashWithA24HourExpiry()
    {
        var token = _sut.IssueToken(_user);

        token.ShouldBe("secret");
        _user.EmailConfirmationTokenHash.ShouldBe("secret-hash");
        _user.EmailConfirmationTokenExpiresAt.ShouldBe(Now.AddHours(24));
    }

    [Fact]
    public async Task SendAsync_EmailsTheToken()
    {
        await _sut.SendAsync(_user, "secret", TestContext.Current.CancellationToken);

        await _emailSender.Received(1).SendEmailConfirmationAsync(_user, "secret", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendAsync_WhenDeliveryFails_DoesNotThrow()
    {
        _emailSender.SendEmailConfirmationAsync(_user, "secret", Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("SMTP server is down"));

        await Should.NotThrowAsync(() => _sut.SendAsync(_user, "secret", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SendAsync_WhenTheRequestIsCancelled_PropagatesTheCancellation()
    {
        _emailSender.SendEmailConfirmationAsync(_user, "secret", Arg.Any<CancellationToken>())
            .ThrowsAsync(new OperationCanceledException());

        await Should.ThrowAsync<OperationCanceledException>(() => _sut.SendAsync(_user, "secret", TestContext.Current.CancellationToken));
    }
}
