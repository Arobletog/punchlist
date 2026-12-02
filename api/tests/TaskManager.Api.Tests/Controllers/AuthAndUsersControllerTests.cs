using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;
using TaskManager.Api.Controllers;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Auth;
using TaskManager.Application.Common;
using TaskManager.Application.Users;
using TaskManager.Domain.Enums;

namespace TaskManager.Api.Tests.Controllers;

public class AuthAndUsersControllerTests
{
    private static readonly UserDto User = new(
        Guid.NewGuid(), "jane@example.com", "Jane Doe", UserRole.User, true, null, DateTime.UtcNow);

    private static readonly AuthResponse Auth = new("jwt-token", DateTime.UtcNow.AddHours(1), User);

    private readonly IAuthService _authService = Substitute.For<IAuthService>();
    private readonly IUserService _userService = Substitute.For<IUserService>();
    private readonly IUserPhotoService _photoService = Substitute.For<IUserPhotoService>();

    private readonly IPasswordResetService _passwordReset = Substitute.For<IPasswordResetService>();

    private AuthController AuthController => new(_authService, _passwordReset);

    private UsersController UsersController => new(_userService, _photoService)
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    [Fact]
    public async Task Register_WithValidRequest_ReturnsCreatedWithTheUser_AndNoToken()
    {
        var request = new RegisterRequest("jane@example.com", "Jane Doe", "Secret123");
        _authService.RegisterAsync(request, Arg.Any<CancellationToken>()).Returns(User);

        var result = await AuthController.Register(request, TestContext.Current.CancellationToken);

        var created = result.ShouldBeOfType<ObjectResult>();
        created.StatusCode.ShouldBe(StatusCodes.Status201Created);
        created.Value.ShouldBe(User);
    }

    [Fact]
    public async Task Register_WhenEmailIsTaken_ReturnsConflictProblem()
    {
        var request = new RegisterRequest("jane@example.com", "Jane Doe", "Secret123");
        _authService.RegisterAsync(request, Arg.Any<CancellationToken>()).Returns(AuthErrors.EmailAlreadyRegistered);

        var result = await AuthController.Register(request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsOkWithToken()
    {
        var request = new LoginRequest("jane@example.com", "Secret123");
        _authService.LoginAsync(request, Arg.Any<CancellationToken>()).Returns(Auth);

        var result = await AuthController.Login(request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(Auth);
    }

    [Fact]
    public async Task Login_WithInvalidCredentials_ReturnsUnauthorizedProblem()
    {
        var request = new LoginRequest("jane@example.com", "Wrong123");
        _authService.LoginAsync(request, Arg.Any<CancellationToken>()).Returns(AuthErrors.InvalidCredentials);

        var result = await AuthController.Login(request, TestContext.Current.CancellationToken);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
        objectResult.Value.ShouldBeOfType<ProblemDetails>().Title.ShouldBe("Invalid email or password.");
    }

    [Fact]
    public async Task Login_BeforeEmailIsConfirmed_ReturnsForbiddenProblemWithItsCode()
    {
        var request = new LoginRequest("jane@example.com", "Secret123");
        _authService.LoginAsync(request, Arg.Any<CancellationToken>()).Returns(AuthErrors.EmailNotConfirmed);

        var result = await AuthController.Login(request, TestContext.Current.CancellationToken);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        objectResult.Value.ShouldBeOfType<ProblemDetails>().Extensions["code"].ShouldBe("auth.email_not_confirmed");
    }

    [Fact]
    public async Task ConfirmEmail_WithAValidToken_ReturnsNoContent()
    {
        var request = new ConfirmEmailRequest(User.Id, "token");
        _authService.ConfirmEmailAsync(request, Arg.Any<CancellationToken>()).Returns(Result.Success());

        var result = await AuthController.ConfirmEmail(request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task ConfirmEmail_WithAnInvalidToken_ReturnsBadRequestProblem()
    {
        var request = new ConfirmEmailRequest(User.Id, "forged");
        _authService.ConfirmEmailAsync(request, Arg.Any<CancellationToken>())
            .Returns(Result.Failure(AuthErrors.InvalidConfirmationLink));

        var result = await AuthController.ConfirmEmail(request, TestContext.Current.CancellationToken);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        objectResult.Value.ShouldBeOfType<ValidationProblemDetails>().Errors.ShouldContainKey("Token");
    }

    [Fact]
    public async Task ResendConfirmation_ReturnsNoContent()
    {
        var request = new ResendConfirmationRequest("jane@example.com");
        _authService.ResendConfirmationAsync(request, Arg.Any<CancellationToken>()).Returns(Result.Success());

        var result = await AuthController.ResendConfirmation(request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task ForgotPassword_ReturnsNoContent()
    {
        var request = new ForgotPasswordRequest("jane@example.com");
        _passwordReset.RequestAsync(request, Arg.Any<CancellationToken>()).Returns(Result.Success());

        var result = await AuthController.ForgotPassword(request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task ResetPassword_WithAValidToken_ReturnsNoContent()
    {
        var request = new ResetPasswordRequest(User.Id, "token", "NewSecret9");
        _passwordReset.ResetAsync(request, Arg.Any<CancellationToken>()).Returns(Result.Success());

        var result = await AuthController.ResetPassword(request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task ResetPassword_WithAnInvalidToken_ReturnsBadRequestProblem()
    {
        var request = new ResetPasswordRequest(User.Id, "forged", "NewSecret9");
        _passwordReset.ResetAsync(request, Arg.Any<CancellationToken>())
            .Returns(Result.Failure(PasswordResetErrors.InvalidLink));

        var result = await AuthController.ResetPassword(request, TestContext.Current.CancellationToken);

        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        objectResult.Value.ShouldBeOfType<ValidationProblemDetails>().Errors.ShouldContainKey("Token");
    }

    [Fact]
    public async Task GetCurrentUser_WhenUserExists_ReturnsOkWithProfile()
    {
        _userService.GetCurrentAsync(Arg.Any<CancellationToken>()).Returns(User);

        var result = await UsersController.GetCurrent(TestContext.Current.CancellationToken);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(User);
    }

    [Fact]
    public async Task GetCurrentUser_WhenUserNoLongerExists_ReturnsNotFoundProblem()
    {
        _userService.GetCurrentAsync(Arg.Any<CancellationToken>()).Returns(UserErrors.NotFound);

        var result = await UsersController.GetCurrent(TestContext.Current.CancellationToken);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task UpdateCurrentUser_ReturnsOkWithTheUpdatedProfile()
    {
        var request = new UpdateProfileRequest("Jane Smith");
        var updated = User with { FullName = "Jane Smith" };
        _userService.UpdateCurrentAsync(request, Arg.Any<CancellationToken>()).Returns(updated);

        var result = await UsersController.UpdateCurrent(request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(updated);
    }

    [Fact]
    public async Task GetPhoto_ReturnsTheImageAsAnImmutableCacheableFile()
    {
        var content = new MemoryStream([1, 2, 3]);
        _photoService.OpenAsync(User.Id, Arg.Any<CancellationToken>()).Returns(new StoredFile(content, "image/png"));
        var controller = UsersController;

        var result = await controller.GetPhoto(User.Id, TestContext.Current.CancellationToken);

        var file = result.ShouldBeOfType<FileStreamResult>();
        file.ContentType.ShouldBe("image/png");
        file.FileStream.ShouldBeSameAs(content);
        controller.Response.Headers.CacheControl.ToString().ShouldContain("immutable");
        controller.Response.Headers.XContentTypeOptions.ToString().ShouldBe("nosniff");
    }

    [Fact]
    public async Task GetPhoto_WhenThereIsNone_ReturnsNotFoundProblem()
    {
        _photoService.OpenAsync(User.Id, Arg.Any<CancellationToken>()).Returns(UserErrors.PhotoNotFound);

        var result = await UsersController.GetPhoto(User.Id, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task UploadPhoto_PassesTheFileToTheUseCase_AndReturnsTheUpdatedUser()
    {
        var updated = User with { PhotoVersion = "v2" };
        var file = new FormFile(new MemoryStream([1, 2, 3]), 0, 3, "photo", "me.png");
        _photoService
            .UploadAsync(User.Id, Arg.Is<PhotoUpload>(upload => upload.Length == 3), Arg.Any<CancellationToken>())
            .Returns(updated);

        var result = await UsersController.UploadPhoto(User.Id, file, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(updated);
    }

    [Fact]
    public async Task UploadPhoto_WithoutAFile_LetsTheUseCaseRejectAnEmptyUpload()
    {
        _photoService
            .UploadAsync(User.Id, Arg.Is<PhotoUpload>(upload => upload.Length == 0), Arg.Any<CancellationToken>())
            .Returns(UserErrors.PhotoEmpty);

        var result = await UsersController.UploadPhoto(User.Id, photo: null, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task UploadPhoto_ForSomeoneElse_ReturnsForbiddenProblem()
    {
        var file = new FormFile(new MemoryStream([1]), 0, 1, "photo", "me.png");
        _photoService.UploadAsync(User.Id, Arg.Any<PhotoUpload>(), Arg.Any<CancellationToken>())
            .Returns(UserErrors.NotAllowed);

        var result = await UsersController.UploadPhoto(User.Id, file, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task RemovePhoto_ReturnsOkWithTheUpdatedUser()
    {
        _photoService.RemoveAsync(User.Id, Arg.Any<CancellationToken>()).Returns(User);

        var result = await UsersController.RemovePhoto(User.Id, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(User);
    }

    [Fact]
    public void Status_ReturnsOkWithServerTime()
    {
        var now = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(now);

        var result = new StatusController(clock).Get();

        result.ShouldBeOfType<OkObjectResult>().Value
            .ShouldBe(new StatusResponse("TaskManager API", "Healthy", now));
    }
}
