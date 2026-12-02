using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Exceptions;
using TaskManager.Application.Features.Auth.Interfaces;
using TaskManager.Application.Features.Users;
using TaskManager.Application.Features.Users.Models;
using TaskManager.Application.Features.Users.Validators;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Tests.Features.Users;

public class UserManagementServiceTests
{
    private const string Password = "Secret123";
    private const string ConfirmationToken = "confirmation-token";
    private static readonly DateTime Now = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly IEmailConfirmationFlow _emailConfirmation = Substitute.For<IEmailConfirmationFlow>();
    private readonly IFileStorage _fileStorage = Substitute.For<IFileStorage>();
    private readonly UserManagementService _sut;

    public UserManagementServiceTests()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());
        _currentUser.IsAdmin.Returns(true);
        _passwordHasher.Hash(Arg.Any<string>()).Returns(call => $"hashed:{call.Arg<string>()}");
        _emailConfirmation.IssueToken(Arg.Any<User>()).Returns(ConfirmationToken);

        _sut = new UserManagementService(
            _users,
            _unitOfWork,
            _currentUser,
            _passwordHasher,
            _emailConfirmation,
            _fileStorage,
            new CreateUserRequestValidator(),
            new UpdateUserRequestValidator(),
            NullLogger<UserManagementService>.Instance);
    }

    [Fact]
    public async Task EveryUseCase_WhenCallerIsNotAnAdmin_IsForbiddenAndTouchesNothing()
    {
        _currentUser.IsAdmin.Returns(false);
        var id = Guid.NewGuid();
        var create = new CreateUserRequest("john@example.com", "John Roe", Password, UserRole.User);
        var update = new UpdateUserRequest("john@example.com", "John Roe", UserRole.Admin, null);

        Func<Task>[] useCases =
        [
            () => _sut.ListAsync(TestContext.Current.CancellationToken),
            () => _sut.GetAsync(id, TestContext.Current.CancellationToken),
            () => _sut.CreateAsync(create, TestContext.Current.CancellationToken),
            () => _sut.UpdateAsync(id, update, TestContext.Current.CancellationToken),
            () => _sut.DeleteAsync(id, TestContext.Current.CancellationToken)
        ];

        foreach (var useCase in useCases)
        {
            var exception = await Should.ThrowAsync<ForbiddenException>(useCase);
            exception.Code.ShouldBe(UserErrors.AdminRequired().Code);
        }

        _users.ReceivedCalls().ShouldBeEmpty();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListAsync_ReturnsEveryUser()
    {
        _users.ListAsync(Arg.Any<CancellationToken>()).Returns(
        [
            User.Create("ann@example.com", "Ann", "hash", UserRole.Admin),
            User.Create("bob@example.com", "Bob", "hash")
        ]);

        var result = await _sut.ListAsync(TestContext.Current.CancellationToken);

        result.Select(user => (user.Email, user.Role)).ShouldBe(
        [
            ("ann@example.com", UserRole.Admin),
            ("bob@example.com", UserRole.User)
        ]);
    }

    [Fact]
    public async Task GetAsync_ReturnsTheUser_OrThrowsNotFound()
    {
        var user = ExistingUser();

        (await _sut.GetAsync(user.Id, TestContext.Current.CancellationToken)).Email.ShouldBe("john@example.com");

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => _sut.GetAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));
        exception.Code.ShouldBe(UserErrors.NotFound().Code);
    }

    [Fact]
    public async Task CreateAsync_WithValidRequest_StoresAnUnconfirmedUserWithTheRequestedRole()
    {
        var request = new CreateUserRequest(" John@Example.com ", "John Roe", Password, UserRole.Admin);

        var result = await _sut.CreateAsync(request, TestContext.Current.CancellationToken);

        result.Role.ShouldBe(UserRole.Admin);
        result.IsEmailConfirmed.ShouldBeFalse();
        _users.Received(1).Add(Arg.Is<User>(user =>
            user.Email == "john@example.com" && user.PasswordHash == $"hashed:{Password}" && user.IsAdmin));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAsync_SendsTheConfirmationEmailToTheNewUser()
    {
        var request = new CreateUserRequest("john@example.com", "John Roe", Password, UserRole.User);

        await _sut.CreateAsync(request, TestContext.Current.CancellationToken);

        await _emailConfirmation.Received(1).SendAsync(
            Arg.Is<User>(user => user.Email == "john@example.com"), ConfirmationToken, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAsync_WhenEmailIsTaken_ThrowsConflict()
    {
        _users.ExistsByEmailAsync("john@example.com", Arg.Any<CancellationToken>()).Returns(true);
        var request = new CreateUserRequest("john@example.com", "John Roe", Password, UserRole.User);

        var exception = await Should.ThrowAsync<ConflictException>(
            () => _sut.CreateAsync(request, TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.EmailTaken().Code);
        _users.DidNotReceive().Add(Arg.Any<User>());
    }

    [Theory]
    [InlineData("not-an-email", "John Roe", Password, UserRole.User, nameof(CreateUserRequest.Email))]
    [InlineData("john@example.com", " ", Password, UserRole.User, nameof(CreateUserRequest.FullName))]
    [InlineData("john@example.com", "John Roe", "weak", UserRole.User, nameof(CreateUserRequest.Password))]
    [InlineData("john@example.com", "John Roe", Password, (UserRole)42, nameof(CreateUserRequest.Role))]
    public async Task CreateAsync_WithInvalidRequest_ThrowsValidationForTheInvalidField(
        string email,
        string fullName,
        string password,
        UserRole role,
        string invalidField)
    {
        var exception = await Should.ThrowAsync<ValidationException>(() => _sut.CreateAsync(
            new CreateUserRequest(email, fullName, password, role), TestContext.Current.CancellationToken));

        exception.Errors.Keys.ShouldBe([invalidField]);
        _users.DidNotReceive().Add(Arg.Any<User>());
    }

    [Fact]
    public async Task UpdateAsync_ChangesNameAndRole_AndKeepsThePasswordWhenNoneIsGiven()
    {
        var user = ExistingUser();
        var request = new UpdateUserRequest("john@example.com", "John Smith", UserRole.Admin, null);

        await _sut.UpdateAsync(user.Id, request, TestContext.Current.CancellationToken);

        user.FullName.ShouldBe("John Smith");
        user.Role.ShouldBe(UserRole.Admin);
        user.PasswordHash.ShouldBe("old-hash");
        user.IsEmailConfirmed.ShouldBeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _emailConfirmation.DidNotReceiveWithAnyArgs().SendAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UpdateAsync_WithANewPassword_StoresItsHash()
    {
        var user = ExistingUser();
        var request = new UpdateUserRequest("john@example.com", "John Roe", UserRole.User, "NewSecret1");

        await _sut.UpdateAsync(user.Id, request, TestContext.Current.CancellationToken);

        user.PasswordHash.ShouldBe("hashed:NewSecret1");
    }

    [Fact]
    public async Task UpdateAsync_WithAWeakNewPassword_ThrowsValidationAndKeepsThePassword()
    {
        var user = ExistingUser();
        var request = new UpdateUserRequest("john@example.com", "John Roe", UserRole.User, "weak");

        var exception = await Should.ThrowAsync<ValidationException>(
            () => _sut.UpdateAsync(user.Id, request, TestContext.Current.CancellationToken));

        exception.Errors.ShouldContainKey(nameof(UpdateUserRequest.Password));
        user.PasswordHash.ShouldBe("old-hash");
    }

    [Fact]
    public async Task UpdateAsync_WithANewEmail_RequiresConfirmationAgainAndEmailsTheNewAddress()
    {
        var user = ExistingUser();
        var request = new UpdateUserRequest("john.new@example.com", "John Roe", UserRole.User, null);

        var result = await _sut.UpdateAsync(user.Id, request, TestContext.Current.CancellationToken);

        result.Email.ShouldBe("john.new@example.com");
        result.IsEmailConfirmed.ShouldBeFalse();
        Received.InOrder(() =>
        {
            _emailConfirmation.IssueToken(user);
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
            _emailConfirmation.SendAsync(user, ConfirmationToken, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task UpdateAsync_WithAnEmailUsedByAnotherAccount_ThrowsConflictAndChangesNothing()
    {
        var user = ExistingUser();
        _users.ExistsByEmailAsync("taken@example.com", Arg.Any<CancellationToken>()).Returns(true);
        var request = new UpdateUserRequest("taken@example.com", "Changed", UserRole.Admin, null);

        var exception = await Should.ThrowAsync<ConflictException>(
            () => _sut.UpdateAsync(user.Id, request, TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.EmailTaken().Code);
        user.FullName.ShouldBe("John Roe");
        user.Role.ShouldBe(UserRole.User);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsync_OnYourOwnAccount_CannotChangeYourRole()
    {
        var admin = ExistingUser(isCurrentUser: true, role: UserRole.Admin);
        var request = new UpdateUserRequest(admin.Email, "Still Admin", UserRole.User, null);

        var exception = await Should.ThrowAsync<ConflictException>(
            () => _sut.UpdateAsync(admin.Id, request, TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.CannotChangeOwnRole().Code);
        admin.Role.ShouldBe(UserRole.Admin);
    }

    [Fact]
    public async Task UpdateAsync_OnYourOwnAccount_CanChangeEverythingElse()
    {
        var admin = ExistingUser(isCurrentUser: true, role: UserRole.Admin);
        var request = new UpdateUserRequest(admin.Email, "Renamed Admin", UserRole.Admin, null);

        var result = await _sut.UpdateAsync(admin.Id, request, TestContext.Current.CancellationToken);

        result.FullName.ShouldBe("Renamed Admin");
    }

    [Fact]
    public async Task UpdateAsync_WhenUserDoesNotExist_ThrowsNotFound()
    {
        var request = new UpdateUserRequest("john@example.com", "John Roe", UserRole.User, null);

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => _sut.UpdateAsync(Guid.NewGuid(), request, TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.NotFound().Code);
    }

    [Fact]
    public async Task DeleteAsync_RemovesTheUserAndTheirPhoto()
    {
        var user = ExistingUser();
        user.SetPhoto("users/john/photo.jpg");

        await _sut.DeleteAsync(user.Id, TestContext.Current.CancellationToken);

        _users.Received(1).Remove(user);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _fileStorage.Received(1).DeleteAsync("users/john/photo.jpg", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteAsync_WhenThePhotoCannotBeDeleted_StillSucceeds()
    {
        var user = ExistingUser();
        user.SetPhoto("users/john/photo.jpg");
        _fileStorage.DeleteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("storage is down"));

        await Should.NotThrowAsync(() => _sut.DeleteAsync(user.Id, TestContext.Current.CancellationToken));

        _users.Received(1).Remove(user);
    }

    [Fact]
    public async Task DeleteAsync_OnYourOwnAccount_IsRefused()
    {
        var admin = ExistingUser(isCurrentUser: true, role: UserRole.Admin);

        var exception = await Should.ThrowAsync<ConflictException>(
            () => _sut.DeleteAsync(admin.Id, TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.CannotDeleteSelf().Code);
        _users.DidNotReceive().Remove(Arg.Any<User>());
    }

    [Fact]
    public async Task DeleteAsync_WhenUserDoesNotExist_ThrowsNotFound()
    {
        var exception = await Should.ThrowAsync<NotFoundException>(
            () => _sut.DeleteAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.NotFound().Code);
    }

    /// <summary>A confirmed user; optionally the signed-in administrator themselves.</summary>
    private User ExistingUser(bool isCurrentUser = false, UserRole role = UserRole.User)
    {
        var user = User.Create("john@example.com", "John Roe", "old-hash", role);
        user.MarkEmailConfirmed(Now);

        if (isCurrentUser)
        {
            _currentUser.UserId.Returns(user.Id);
        }

        _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        return user;
    }

    [Fact]
    public async Task UpdateAsync_ChangingYourOwnEmail_IsRefused_SoATypoCannotLockTheAdministratorOut()
    {
        var admin = ExistingUser(isCurrentUser: true, role: UserRole.Admin);
        var request = new UpdateUserRequest("typo@example.com", "John Roe", UserRole.Admin, null);

        var exception = await Should.ThrowAsync<ConflictException>(
            () => _sut.UpdateAsync(admin.Id, request, TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.CannotChangeOwnEmail().Code);
        admin.Email.ShouldBe("john@example.com");
        admin.IsEmailConfirmed.ShouldBeTrue();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
