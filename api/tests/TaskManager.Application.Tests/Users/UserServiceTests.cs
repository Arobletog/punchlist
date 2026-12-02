using NSubstitute;
using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Application.Users;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Tests.Users;

public class UserServiceTests
{
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UserService _sut;

    public UserServiceTests() =>
        _sut = new UserService(_users, _unitOfWork, _currentUser, new UpdateProfileRequestValidator());

    [Fact]
    public async Task GetCurrentAsync_WhenUserExists_ReturnsProfileWithoutPasswordHash()
    {
        var user = SignedInUser();
        user.SetPhoto("users/abc/version-1.jpg");

        var result = await _sut.GetCurrentAsync(TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(new UserDto(
            user.Id, "jane@example.com", "Jane Doe", UserRole.User, false, "version-1", user.CreatedAt));
    }

    [Fact]
    public async Task GetCurrentAsync_WhenUserWasDeleted_ReturnsNotFound()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await _sut.GetCurrentAsync(TestContext.Current.CancellationToken);

        result.Error.ShouldBe(UserErrors.NotFound);
    }

    [Fact]
    public async Task UpdateCurrentAsync_WithValidName_RenamesAndSaves()
    {
        var user = SignedInUser();

        var result = await _sut.UpdateCurrentAsync(new UpdateProfileRequest("  Jane Smith "), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.FullName.ShouldBe("Jane Smith");
        user.FullName.ShouldBe("Jane Smith");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UpdateCurrentAsync_WithBlankName_ReturnsValidationErrorAndDoesNotSave(string fullName)
    {
        var user = SignedInUser();

        var result = await _sut.UpdateCurrentAsync(new UpdateProfileRequest(fullName), TestContext.Current.CancellationToken);

        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey(nameof(UpdateProfileRequest.FullName));
        user.FullName.ShouldBe("Jane Doe");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateCurrentAsync_WhenUserWasDeleted_ReturnsNotFound()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await _sut.UpdateCurrentAsync(new UpdateProfileRequest("Jane"), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(UserErrors.NotFound);
    }

    private User SignedInUser()
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hashed");
        _currentUser.UserId.Returns(user.Id);
        _users.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        return user;
    }
}
