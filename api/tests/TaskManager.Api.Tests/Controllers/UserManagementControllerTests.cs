using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;
using TaskManager.Api.Controllers;
using TaskManager.Application.Common;
using TaskManager.Application.Users;
using TaskManager.Domain.Enums;

namespace TaskManager.Api.Tests.Controllers;

public class UserManagementControllerTests
{
    private static readonly UserDto User = new(
        Guid.NewGuid(), "john@example.com", "John Roe", UserRole.User, false, null, DateTime.UtcNow);

    private readonly IUserManagementService _service = Substitute.For<IUserManagementService>();
    private readonly UserManagementController _sut;

    public UserManagementControllerTests() => _sut = new UserManagementController(_service);

    [Fact]
    public void Controller_IsRestrictedToAdministrators()
    {
        var authorize = typeof(UserManagementController).GetCustomAttribute<AuthorizeAttribute>();

        authorize.ShouldNotBeNull();
        authorize.Roles.ShouldBe("Admin");
    }

    [Fact]
    public async Task List_ReturnsOkWithUsers()
    {
        _service.ListAsync(Arg.Any<CancellationToken>())
            .Returns(Result<IReadOnlyList<UserDto>>.Success([User]));

        var result = await _sut.List(TestContext.Current.CancellationToken);

        result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeAssignableTo<IReadOnlyList<UserDto>>()!.ShouldHaveSingleItem().ShouldBe(User);
    }

    [Fact]
    public async Task List_WhenTheUseCaseRefuses_ReturnsForbiddenProblem()
    {
        _service.ListAsync(Arg.Any<CancellationToken>())
            .Returns(Result<IReadOnlyList<UserDto>>.Failure(UserErrors.AdminRequired));

        var result = await _sut.List(TestContext.Current.CancellationToken);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task Get_ReturnsOk_OrNotFoundProblem()
    {
        var missing = Guid.NewGuid();
        _service.GetAsync(User.Id, Arg.Any<CancellationToken>()).Returns(User);
        _service.GetAsync(missing, Arg.Any<CancellationToken>()).Returns(UserErrors.NotFound);

        (await _sut.Get(User.Id, TestContext.Current.CancellationToken)).ShouldBeOfType<OkObjectResult>().Value.ShouldBe(User);
        (await _sut.Get(missing, TestContext.Current.CancellationToken))
            .ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task Create_ReturnsCreatedPointingAtTheNewUser()
    {
        var request = new CreateUserRequest("john@example.com", "John Roe", "Secret123", UserRole.User);
        _service.CreateAsync(request, Arg.Any<CancellationToken>()).Returns(User);

        var result = await _sut.Create(request, TestContext.Current.CancellationToken);

        var created = result.ShouldBeOfType<CreatedAtActionResult>();
        created.ActionName.ShouldBe(nameof(UserManagementController.Get));
        created.RouteValues!["id"].ShouldBe(User.Id);
        created.Value.ShouldBe(User);
    }

    [Fact]
    public async Task Create_WhenEmailIsTaken_ReturnsConflictProblem()
    {
        var request = new CreateUserRequest("john@example.com", "John Roe", "Secret123", UserRole.User);
        _service.CreateAsync(request, Arg.Any<CancellationToken>()).Returns(UserErrors.EmailTaken);

        var result = await _sut.Create(request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Update_ReturnsOkWithTheUpdatedUser()
    {
        var request = new UpdateUserRequest("john@example.com", "John Smith", UserRole.Admin, null);
        var updated = User with { FullName = "John Smith", Role = UserRole.Admin };
        _service.UpdateAsync(User.Id, request, Arg.Any<CancellationToken>()).Returns(updated);

        var result = await _sut.Update(User.Id, request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(updated);
    }

    [Fact]
    public async Task Update_WhenChangingYourOwnRole_ReturnsConflictProblem()
    {
        var request = new UpdateUserRequest("john@example.com", "John Roe", UserRole.User, null);
        _service.UpdateAsync(User.Id, request, Arg.Any<CancellationToken>()).Returns(UserErrors.CannotChangeOwnRole);

        var result = await _sut.Update(User.Id, request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Delete_ReturnsNoContent()
    {
        _service.DeleteAsync(User.Id, Arg.Any<CancellationToken>()).Returns(Result.Success());

        var result = await _sut.Delete(User.Id, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_WhenDeletingYourself_ReturnsConflictProblem()
    {
        _service.DeleteAsync(User.Id, Arg.Any<CancellationToken>())
            .Returns(Result.Failure(UserErrors.CannotDeleteSelf));

        var result = await _sut.Delete(User.Id, TestContext.Current.CancellationToken);

        var problem = result.ShouldBeOfType<ObjectResult>();
        problem.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        problem.Value.ShouldBeOfType<ProblemDetails>().Title.ShouldBe("You cannot delete your own account.");
    }
}
