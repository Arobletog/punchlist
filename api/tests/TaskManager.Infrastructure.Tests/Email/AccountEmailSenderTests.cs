using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using TaskManager.Domain.Entities;
using TaskManager.Infrastructure.Email;
using TaskManager.Infrastructure.Email.Interfaces;

namespace TaskManager.Infrastructure.Tests.Email;

public class AccountEmailSenderTests
{
    private static readonly EmailOptions EmailOptions = new()
    {
        Host = "localhost",
        FromAddress = "no-reply@punchlist.local",
        ConfirmationUrl = "http://localhost:4200/confirm-email",
        PasswordResetUrl = "http://localhost:4200/reset-password"
    };

    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly AccountEmailSender _sut;
    private EmailMessage? _sent;

    public AccountEmailSenderTests()
    {
        _emailSender.SendAsync(Arg.Do<EmailMessage>(message => _sent = message), Arg.Any<CancellationToken>());
        _sut = new AccountEmailSender(_emailSender, Options.Create(EmailOptions));
    }

    [Fact]
    public async Task SendEmailConfirmation_IsAddressedToTheUser()
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hashed");

        await _sut.SendEmailConfirmationAsync(user, "token", TestContext.Current.CancellationToken);

        _sent.ShouldNotBeNull();
        _sent.ToAddress.ShouldBe("jane@example.com");
        _sent.ToName.ShouldBe("Jane Doe");
        _sent.Subject.ShouldBe("Confirm your Punchlist email");
    }

    [Fact]
    public async Task SendEmailConfirmation_LinksToTheFrontendWithTheUserIdAndTheEscapedToken()
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hashed");
        var expectedLink = $"http://localhost:4200/confirm-email?userId={user.Id}&token=a%2Bb%2Fc%3D";

        await _sut.SendEmailConfirmationAsync(user, "a+b/c=", TestContext.Current.CancellationToken);

        _sent!.TextBody.ShouldContain(expectedLink);
        _sent.HtmlBody.ShouldContain(expectedLink.Replace("&", "&amp;"));
    }

    [Fact]
    public async Task SendPasswordReset_LinksToTheResetPage_AndSaysTheLinkIsShortLivedAndSingleUse()
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hashed");
        var expectedLink = $"http://localhost:4200/reset-password?userId={user.Id}&token=a%2Bb";

        await _sut.SendPasswordResetAsync(user, "a+b", TestContext.Current.CancellationToken);

        _sent.ShouldNotBeNull();
        _sent.ToAddress.ShouldBe("jane@example.com");
        _sent.Subject.ShouldBe("Reset your Punchlist password");
        _sent.TextBody.ShouldContain(expectedLink);
        _sent.HtmlBody.ShouldContain(expectedLink.Replace("&", "&amp;"));
        _sent.TextBody.ShouldContain("1 hour");
        _sent.TextBody.ShouldContain("ignore this email");
        _sent.TextBody.ShouldNotContain("confirm-email");
    }

    [Fact]
    public async Task SendEmailConfirmation_EncodesTheUserNameInTheHtmlBody()
    {
        var user = User.Create("jane@example.com", "<script>alert(1)</script>", "hashed");

        await _sut.SendEmailConfirmationAsync(user, "token", TestContext.Current.CancellationToken);

        _sent!.HtmlBody.ShouldNotContain("<script>");
        _sent.HtmlBody.ShouldContain("&lt;script&gt;");
    }

    [Fact]
    public async Task SendEmailConfirmation_NeverContainsThePasswordHash()
    {
        var user = User.Create("jane@example.com", "Jane Doe", "super-secret-hash");

        await _sut.SendEmailConfirmationAsync(user, "token", TestContext.Current.CancellationToken);

        _sent!.TextBody.ShouldNotContain("super-secret-hash");
        _sent.HtmlBody.ShouldNotContain("super-secret-hash");
    }
}
