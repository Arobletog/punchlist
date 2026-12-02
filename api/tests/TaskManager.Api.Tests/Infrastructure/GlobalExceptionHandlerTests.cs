using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using TaskManager.Api.Infrastructure;
using TaskManager.Application.Exceptions;
using TaskManager.Domain.Common;

namespace TaskManager.Api.Tests.Infrastructure;

public class GlobalExceptionHandlerTests
{
    private readonly IProblemDetailsService _problemWriter = Substitute.For<IProblemDetailsService>();
    private readonly DefaultHttpContext _httpContext = new();
    private readonly GlobalExceptionHandler _sut;

    public GlobalExceptionHandlerTests()
    {
        _problemWriter.TryWriteAsync(Arg.Any<ProblemDetailsContext>()).Returns(true);
        _httpContext.Response.Body = new MemoryStream();
        _sut = new GlobalExceptionHandler(_problemWriter, NullLogger<GlobalExceptionHandler>.Instance);
    }

    public static TheoryData<Exception, int> ExpectedFailures => new()
    {
        { new BadRequestException("bad", "Bad request."), StatusCodes.Status400BadRequest },
        { new UnauthorizedException("unauthorized", "Who are you?"), StatusCodes.Status401Unauthorized },
        { new ForbiddenException("forbidden", "Not for you."), StatusCodes.Status403Forbidden },
        { new NotFoundException("missing", "Not here."), StatusCodes.Status404NotFound },
        { new ConflictException("conflict", "Already there."), StatusCodes.Status409Conflict }
    };

    [Theory]
    [MemberData(nameof(ExpectedFailures))]
    public void Describe_MapsEachApplicationExceptionToItsStatus_WithCodeAndMessage(Exception exception, int status)
    {
        var problem = GlobalExceptionHandler.Describe(exception);

        problem.Status.ShouldBe(status);
        problem.Title.ShouldBe(exception.Message);
        problem.Extensions["code"].ShouldBe(((AppException)exception).Code);
    }

    [Fact]
    public void Describe_ValidationException_Returns400WithTheMessagesGroupedByField()
    {
        var exception = new ValidationException(new ValidationResult(
        [
            new ValidationFailure("Title", "Title is required."),
            new ValidationFailure("Title", "Title is required."),
            new ValidationFailure("DueDate", "Due date cannot be in the past.")
        ]));

        var problem = GlobalExceptionHandler.Describe(exception).ShouldBeOfType<ValidationProblemDetails>();

        problem.Status.ShouldBe(StatusCodes.Status400BadRequest);
        problem.Extensions["code"].ShouldBe(ValidationException.ErrorCode);
        problem.Errors["Title"].ShouldBe(["Title is required."]);
        problem.Errors["DueDate"].ShouldBe(["Due date cannot be in the past."]);
    }

    [Fact]
    public void Describe_DomainException_Returns400WithItsMessage()
    {
        var problem = GlobalExceptionHandler.Describe(new DomainException("Title is required."));

        problem.Status.ShouldBe(StatusCodes.Status400BadRequest);
        problem.Title.ShouldBe("Title is required.");
    }

    [Fact]
    public void Describe_AnythingElse_Returns500WithoutLeakingTheMessage()
    {
        var problem = GlobalExceptionHandler.Describe(new InvalidOperationException("connection string: secret"));

        problem.Status.ShouldBe(StatusCodes.Status500InternalServerError);
        problem.Title.ShouldBe("An unexpected error occurred.");
        problem.Extensions.ShouldNotContainKey("code");
    }

    [Fact]
    public void Describe_ABodyTheServerCouldNotRead_KeepsItsOwnStatus()
    {
        var exception = new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge);

        var problem = GlobalExceptionHandler.Describe(exception);

        problem.Status.ShouldBe(StatusCodes.Status413PayloadTooLarge);
        problem.Title.ShouldBe("The request could not be read.");
    }

    [Fact]
    public async Task TryHandleAsync_SetsTheStatusAndWritesTheProblem()
    {
        var exception = new NotFoundException("task.not_found", "The task was not found.");

        var handled = await _sut.TryHandleAsync(_httpContext, exception, TestContext.Current.CancellationToken);

        handled.ShouldBeTrue();
        _httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        await _problemWriter.Received(1).TryWriteAsync(Arg.Is<ProblemDetailsContext>(context =>
            context.ProblemDetails.Status == StatusCodes.Status404NotFound &&
            (string)context.ProblemDetails.Extensions["code"]! == "task.not_found"));
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheClientDoesNotAcceptJson_StillAnswersWithTheProblem()
    {
        _problemWriter.TryWriteAsync(Arg.Any<ProblemDetailsContext>()).Returns(false);

        var handled = await _sut.TryHandleAsync(
            _httpContext, new NotFoundException("user.photo_not_found", "This user has no photo."), TestContext.Current.CancellationToken);

        handled.ShouldBeTrue();
        _httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        _httpContext.Response.ContentType.ShouldBe("application/problem+json");
        _httpContext.Response.Body.Length.ShouldBeGreaterThan(0);
    }
}
