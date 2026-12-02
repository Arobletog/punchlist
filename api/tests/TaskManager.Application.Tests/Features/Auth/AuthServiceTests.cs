using NSubstitute;
using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Exceptions;
using TaskManager.Application.Features.Auth;
using TaskManager.Application.Features.Auth.Interfaces;
using TaskManager.Application.Features.Auth.Models;
using TaskManager.Application.Features.Auth.Validators;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Tests.Features.Auth;

public class AuthServiceTests
{
    private const string Password = "Secret123";
    private const string ConfirmationToken = "confirmation-token";
    private const string ConfirmationTokenHash = "confirmation-token-hash";
    private static readonly DateTime Now = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly AccessToken Token = new("jwt-token", Now.AddHours(1));

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IActivityLogRepository _activityLog = Substitute.For<IActivityLogRepository>();
    private readonly IRequestContext _requestContext = Substitute.For<IRequestContext>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IJwtTokenGenerator _tokenGenerator = Substitute.For<IJwtTokenGenerator>();
    private readonly ISecureTokenGenerator _confirmationTokens =
        Substitute.For<ISecureTokenGenerator>();
    private readonly IEmailConfirmationFlow _emailConfirmation = Substitute.For<IEmailConfirmationFlow>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _clock.UtcNow.Returns(Now);
        _requestContext.Client.Returns(ClientInfo.None);
        _passwordHasher.Hash(Password).Returns("hashed");
        _passwordHasher.Verify("hashed", Password).Returns(true);
        _tokenGenerator.Generate(Arg.Any<User>()).Returns(Token);
        _confirmationTokens.Hash(ConfirmationToken).Returns(ConfirmationTokenHash);
        _emailConfirmation.IssueToken(Arg.Any<User>()).Returns(ConfirmationToken);

        _sut = new AuthService(
            _users,
            _activityLog,
            _requestContext,
            _unitOfWork,
            _passwordHasher,
            _tokenGenerator,
            _confirmationTokens,
            _emailConfirmation,
            _clock,
            new RegisterRequestValidator(),
            new LoginRequestValidator(),
            new ConfirmEmailRequestValidator(),
            new ResendConfirmationRequestValidator());
    }

    [Fact]
    public async Task RegisterAsync_WithValidRequest_StoresAnUnconfirmedUserWithHashedPassword()
    {
        var request = new RegisterRequest("Jane@Example.com", "Jane Doe", Password);

        var result = await _sut.RegisterAsync(request, TestContext.Current.CancellationToken);

        result.Email.ShouldBe("jane@example.com");
        result.IsEmailConfirmed.ShouldBeFalse();
        _users.Received(1).Add(Arg.Is<User>(user =>
            user.Email == "jane@example.com" && user.PasswordHash == "hashed" && !user.IsEmailConfirmed));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterAsync_SendsTheConfirmationEmail_OnlyAfterTheUserIsSaved()
    {
        var request = new RegisterRequest("jane@example.com", "Jane Doe", Password);

        await _sut.RegisterAsync(request, TestContext.Current.CancellationToken);

        Received.InOrder(() =>
        {
            _emailConfirmation.IssueToken(Arg.Any<User>());
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
            _emailConfirmation.SendAsync(Arg.Any<User>(), ConfirmationToken, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task RegisterAsync_DoesNotSignTheUserIn()
    {
        await _sut.RegisterAsync(new RegisterRequest("jane@example.com", "Jane Doe", Password), TestContext.Current.CancellationToken);

        _tokenGenerator.DidNotReceive().Generate(Arg.Any<User>());
    }

    [Fact]
    public async Task RegisterAsync_WhenEmailIsTaken_ThrowsConflictAndDoesNotStoreUserOrSendEmail()
    {
        _users.ExistsByEmailAsync("jane@example.com", Arg.Any<CancellationToken>()).Returns(true);
        var request = new RegisterRequest("JANE@example.com", "Jane Doe", Password);

        var exception = await Should.ThrowAsync<ConflictException>(
            () => _sut.RegisterAsync(request, TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(AuthErrors.EmailAlreadyRegistered().Code);
        _users.DidNotReceive().Add(Arg.Any<User>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _emailConfirmation.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("not-an-email", "Jane Doe", Password, nameof(RegisterRequest.Email))]
    [InlineData("jane@example.com", "", Password, nameof(RegisterRequest.FullName))]
    [InlineData("jane@example.com", "Jane Doe", "Sh0rt", nameof(RegisterRequest.Password))]
    [InlineData("jane@example.com", "Jane Doe", "alllowercase1", nameof(RegisterRequest.Password))]
    [InlineData("jane@example.com", "Jane Doe", "ALLUPPERCASE1", nameof(RegisterRequest.Password))]
    [InlineData("jane@example.com", "Jane Doe", "NoDigitsHere", nameof(RegisterRequest.Password))]
    public async Task RegisterAsync_WithInvalidRequest_ThrowsValidationForTheInvalidField(
        string email,
        string fullName,
        string password,
        string invalidField)
    {
        var exception = await Should.ThrowAsync<ValidationException>(
            () => _sut.RegisterAsync(new RegisterRequest(email, fullName, password), TestContext.Current.CancellationToken));

        exception.Errors.Keys.ShouldBe([invalidField]);
        _users.DidNotReceive().Add(Arg.Any<User>());
    }

    [Fact]
    public async Task LoginAsync_WithValidCredentialsAndConfirmedEmail_ReturnsToken()
    {
        var user = ExistingUser(confirmed: true);

        var result = await _sut.LoginAsync(new LoginRequest(" JANE@example.com ", Password), TestContext.Current.CancellationToken);

        result.AccessToken.ShouldBe(Token.Value);
        result.ExpiresAtUtc.ShouldBe(Token.ExpiresAtUtc);
        result.User.Id.ShouldBe(user.Id);
    }

    [Fact]
    public async Task LoginAsync_WhenSuccessful_RecordsTheSignInInTheActivityLog()
    {
        var user = ExistingUser(confirmed: true);

        await _sut.LoginAsync(new LoginRequest("jane@example.com", Password), TestContext.Current.CancellationToken);

        _activityLog.Received(1).Add(Arg.Is<ActivityLogEntry>(entry =>
            entry.Action == ActivityAction.SignedIn && entry.ActorId == user.Id && entry.OccurredAt == Now));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoginAsync_RecordsWhereTheSignInCameFrom()
    {
        ExistingUser(confirmed: true);
        _requestContext.Client.Returns(new ClientInfo(
            "203.0.113.7", "Mozilla/5.0 (iPhone; CPU iPhone OS 17_5 like Mac OS X) Version/17.5 Mobile/15E148 Safari/604.1", "CR"));

        await _sut.LoginAsync(new LoginRequest("jane@example.com", Password), TestContext.Current.CancellationToken);

        _activityLog.Received(1).Add(Arg.Is<ActivityLogEntry>(entry =>
            entry.IpAddress == "203.0.113.7" &&
            entry.CountryCode == "CR" &&
            entry.Browser == "Safari 17" &&
            entry.OperatingSystem == "iOS 17" &&
            entry.DeviceType == "Mobile"));
    }

    [Fact]
    public async Task LoginAsync_BeforeTheEmailIsConfirmed_IsRefusedWithoutIssuingAToken()
    {
        ExistingUser(confirmed: false);

        var exception = await Should.ThrowAsync<ForbiddenException>(
            () => _sut.LoginAsync(new LoginRequest("jane@example.com", Password), TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(AuthErrors.EmailNotConfirmed().Code);
        _tokenGenerator.DidNotReceive().Generate(Arg.Any<User>());
        _activityLog.DidNotReceive().Add(Arg.Any<ActivityLogEntry>());
    }

    [Fact]
    public async Task LoginAsync_WithWrongPasswordOnAnUnconfirmedAccount_DoesNotRevealThatItIsUnconfirmed()
    {
        ExistingUser(confirmed: false);

        var exception = await Should.ThrowAsync<UnauthorizedException>(
            () => _sut.LoginAsync(new LoginRequest("jane@example.com", "Wrong123"), TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(AuthErrors.InvalidCredentials().Code);
    }

    [Fact]
    public async Task LoginAsync_WithWrongPassword_ThrowsInvalidCredentials()
    {
        ExistingUser(confirmed: true);

        var exception = await Should.ThrowAsync<UnauthorizedException>(
            () => _sut.LoginAsync(new LoginRequest("jane@example.com", "Wrong123"), TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(AuthErrors.InvalidCredentials().Code);
        _tokenGenerator.DidNotReceive().Generate(Arg.Any<User>());
        _activityLog.DidNotReceive().Add(Arg.Any<ActivityLogEntry>());
    }

    [Fact]
    public async Task LoginAsync_WithUnknownEmail_ThrowsTheSameErrorAsWrongPassword()
    {
        var exception = await Should.ThrowAsync<UnauthorizedException>(
            () => _sut.LoginAsync(new LoginRequest("nobody@example.com", Password), TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(AuthErrors.InvalidCredentials().Code);

        // The same amount of hashing as a wrong password, so the response time does not tell them apart.
        _passwordHasher.Received(1).Hash(Password);
    }

    [Theory]
    [InlineData("", Password)]
    [InlineData("jane@example.com", "")]
    public async Task LoginAsync_WithMissingFields_ThrowsValidation(string email, string password)
    {
        await Should.ThrowAsync<ValidationException>(
            () => _sut.LoginAsync(new LoginRequest(email, password), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConfirmEmailAsync_WithTheIssuedToken_ConfirmsTheUserAndSaves()
    {
        var user = ExistingUser(confirmed: false);
        user.IssueEmailConfirmationToken(ConfirmationTokenHash, Now.AddHours(24));

        await _sut.ConfirmEmailAsync(
            new ConfirmEmailRequest(user.Id, ConfirmationToken), TestContext.Current.CancellationToken);

        user.IsEmailConfirmed.ShouldBeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConfirmEmailAsync_WithAWrongToken_IsRejectedAndNothingIsSaved()
    {
        var user = ExistingUser(confirmed: false);
        user.IssueEmailConfirmationToken(ConfirmationTokenHash, Now.AddHours(24));
        _confirmationTokens.Hash("forged").Returns("forged-hash");

        var exception = await Should.ThrowAsync<ValidationException>(
            () => _sut.ConfirmEmailAsync(new ConfirmEmailRequest(user.Id, "forged"), TestContext.Current.CancellationToken));

        exception.Errors.Single().Value.ShouldBe(AuthErrors.InvalidConfirmationLink().Errors.Single().Value);
        user.IsEmailConfirmed.ShouldBeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConfirmEmailAsync_WithAnExpiredToken_IsRejected()
    {
        var user = ExistingUser(confirmed: false);
        user.IssueEmailConfirmationToken(ConfirmationTokenHash, Now.AddMinutes(-1));

        var exception = await Should.ThrowAsync<ValidationException>(() => _sut.ConfirmEmailAsync(
            new ConfirmEmailRequest(user.Id, ConfirmationToken), TestContext.Current.CancellationToken));

        exception.Errors.Single().Value.ShouldBe(AuthErrors.InvalidConfirmationLink().Errors.Single().Value);
    }

    [Fact]
    public async Task ConfirmEmailAsync_ForAnUnknownUser_ThrowsTheSameErrorAsAWrongToken()
    {
        var exception = await Should.ThrowAsync<ValidationException>(() => _sut.ConfirmEmailAsync(
            new ConfirmEmailRequest(Guid.NewGuid(), ConfirmationToken), TestContext.Current.CancellationToken));

        exception.Errors.Single().Value.ShouldBe(AuthErrors.InvalidConfirmationLink().Errors.Single().Value);
    }

    [Fact]
    public async Task ConfirmEmailAsync_WithAnEmptyToken_ThrowsValidationWithoutLookingUpTheUser()
    {
        await Should.ThrowAsync<ValidationException>(
            () => _sut.ConfirmEmailAsync(new ConfirmEmailRequest(Guid.NewGuid(), ""), TestContext.Current.CancellationToken));

        await _users.DidNotReceiveWithAnyArgs().GetByIdAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ResendConfirmationAsync_ForAnUnconfirmedUser_IssuesANewTokenAndSendsIt()
    {
        var user = ExistingUser(confirmed: false);

        await _sut.ResendConfirmationAsync(
            new ResendConfirmationRequest("Jane@example.com"), TestContext.Current.CancellationToken);

        _emailConfirmation.Received(1).IssueToken(user);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _emailConfirmation.Received(1).SendAsync(user, ConfirmationToken, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResendConfirmationAsync_ForAConfirmedUser_SucceedsWithoutSendingAnything()
    {
        ExistingUser(confirmed: true);

        await _sut.ResendConfirmationAsync(
            new ResendConfirmationRequest("jane@example.com"), TestContext.Current.CancellationToken);

        await _emailConfirmation.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ResendConfirmationAsync_ForAnUnknownEmail_SucceedsSoAccountsCannotBeDiscovered()
    {
        await _sut.ResendConfirmationAsync(
            new ResendConfirmationRequest("nobody@example.com"), TestContext.Current.CancellationToken);

        await _emailConfirmation.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    private User ExistingUser(bool confirmed)
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hashed");

        if (confirmed)
        {
            user.MarkEmailConfirmed(Now.AddDays(-1));
        }

        _users.GetByEmailAsync("jane@example.com", Arg.Any<CancellationToken>()).Returns(user);
        _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        return user;
    }

    [Fact]
    public async Task ResendConfirmationAsync_WithoutAnEmail_ThrowsValidationAndLooksNobodyUp()
    {
        var exception = await Should.ThrowAsync<ValidationException>(
            () => _sut.ResendConfirmationAsync(new ResendConfirmationRequest(""), TestContext.Current.CancellationToken));

        exception.Errors.Keys.ShouldBe([nameof(ResendConfirmationRequest.Email)]);
        await _users.DidNotReceiveWithAnyArgs().GetByEmailAsync(default!, TestContext.Current.CancellationToken);
    }
}
