using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Auth;
using TaskManager.Application.Common;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Tests.Auth;

public class PasswordResetServiceTests
{
    private const string NewPassword = "NewSecret9";
    private static readonly DateTime Now = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ISecureTokenGenerator _tokens = Substitute.For<ISecureTokenGenerator>();
    private readonly IAccountEmailSender _emailSender = Substitute.For<IAccountEmailSender>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly User _user = User.Create("jane@example.com", "Jane Doe", "old-hash");
    private readonly PasswordResetService _sut;

    public PasswordResetServiceTests()
    {
        _clock.UtcNow.Returns(Now);
        _tokens.Generate().Returns(new SecureToken("secret", "secret-hash"));
        _tokens.Hash("secret").Returns("secret-hash");
        _passwordHasher.Hash(NewPassword).Returns("new-hash");
        _users.GetByEmailAsync("jane@example.com", Arg.Any<CancellationToken>()).Returns(_user);
        _users.GetByIdAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(_user);

        _sut = new PasswordResetService(
            _users,
            _unitOfWork,
            _passwordHasher,
            _tokens,
            _emailSender,
            _clock,
            new ForgotPasswordRequestValidator(),
            new ResetPasswordRequestValidator(),
            NullLogger<PasswordResetService>.Instance);
    }

    [Fact]
    public async Task RequestAsync_ForAKnownEmail_StoresOnlyTheTokenHashForOneHour_AndEmailsTheSecret()
    {
        var result = await _sut.RequestAsync(new ForgotPasswordRequest(" Jane@Example.com "), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _user.PasswordResetTokenHash.ShouldBe("secret-hash");
        _user.PasswordResetTokenExpiresAt.ShouldBe(Now.AddHours(1));
        Received.InOrder(() =>
        {
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
            _emailSender.SendPasswordResetAsync(_user, "secret", Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task RequestAsync_ForAnUnknownEmail_SucceedsAndSendsNothing_SoAccountsCannotBeDiscovered()
    {
        var result = await _sut.RequestAsync(new ForgotPasswordRequest("nobody@example.com"), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        await _emailSender.DidNotReceiveWithAnyArgs().SendPasswordResetAsync(default!, default!, TestContext.Current.CancellationToken);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RequestAsync_WhenTheEmailCannotBeSent_StillSucceeds_SoTheAnswerDoesNotGiveTheAccountAway()
    {
        _emailSender.SendPasswordResetAsync(_user, "secret", Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("SMTP server is down"));

        var result = await _sut.RequestAsync(new ForgotPasswordRequest("jane@example.com"), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task RequestAsync_WithoutAnEmail_ReturnsValidationError()
    {
        var result = await _sut.RequestAsync(new ForgotPasswordRequest(""), TestContext.Current.CancellationToken);

        result.Error!.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public async Task RequestAsync_DoesNotChangeThePassword()
    {
        await _sut.RequestAsync(new ForgotPasswordRequest("jane@example.com"), TestContext.Current.CancellationToken);

        _user.PasswordHash.ShouldBe("old-hash");
    }

    [Fact]
    public async Task ResetAsync_WithTheEmailedToken_SetsTheHashedPasswordAndSaves()
    {
        _user.IssuePasswordResetToken("secret-hash", Now.AddHours(1));

        var result = await _sut.ResetAsync(new ResetPasswordRequest(_user.Id, "secret", NewPassword), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _user.PasswordHash.ShouldBe("new-hash");
        _user.IsEmailConfirmed.ShouldBeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResetAsync_WithAWrongToken_IsRejectedAndNothingIsSaved()
    {
        _user.IssuePasswordResetToken("secret-hash", Now.AddHours(1));
        _tokens.Hash("forged").Returns("forged-hash");

        var result = await _sut.ResetAsync(new ResetPasswordRequest(_user.Id, "forged", NewPassword), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(PasswordResetErrors.InvalidLink);
        _user.PasswordHash.ShouldBe("old-hash");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResetAsync_WithAnExpiredToken_IsRejected()
    {
        _user.IssuePasswordResetToken("secret-hash", Now.AddMinutes(-1));

        var result = await _sut.ResetAsync(new ResetPasswordRequest(_user.Id, "secret", NewPassword), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(PasswordResetErrors.InvalidLink);
    }

    [Fact]
    public async Task ResetAsync_ForAnUnknownUser_ReturnsTheSameErrorAsAWrongToken()
    {
        var result = await _sut.ResetAsync(new ResetPasswordRequest(Guid.NewGuid(), "secret", NewPassword), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(PasswordResetErrors.InvalidLink);
    }

    [Theory]
    [InlineData("weak")]
    [InlineData("alllowercase1")]
    [InlineData("NoDigitsHere")]
    public async Task ResetAsync_AppliesThePasswordPolicy_BeforeLookingAtTheToken(string password)
    {
        _user.IssuePasswordResetToken("secret-hash", Now.AddHours(1));

        var result = await _sut.ResetAsync(new ResetPasswordRequest(_user.Id, "secret", password), TestContext.Current.CancellationToken);

        result.Error!.ValidationErrors!.Keys.ShouldBe([nameof(ResetPasswordRequest.NewPassword)]);
        _user.PasswordResetTokenHash.ShouldBe("secret-hash");
    }
}
