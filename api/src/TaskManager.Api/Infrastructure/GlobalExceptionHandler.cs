using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TaskManager.Application.Exceptions;
using TaskManager.Domain.Common;

namespace TaskManager.Api.Infrastructure;

/// <summary>
/// The one place where exceptions become responses. The exceptions of the Application layer are
/// expected outcomes and map to 4xx; anything else is a fault, logged and reported as a plain 500.
/// </summary>
internal sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var problem = Describe(exception);

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception while processing {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogDebug("Handled {ExceptionType} for {Method} {Path}",
                exception.GetType().Name, httpContext.Request.Method, httpContext.Request.Path);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;

        var written = await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });

        // The problem writer declines when the client does not accept JSON (an <img> asking for a
        // photo that is gone). The failure is still ours to report.
        if (!written)
        {
            await httpContext.Response.WriteAsJsonAsync(
                problem, problem.GetType(), options: null, "application/problem+json", cancellationToken);
        }

        return true;
    }

    internal static ProblemDetails Describe(Exception exception) => exception switch
    {
        ValidationException validation => WithCode(
            new ValidationProblemDetails(validation.Errors.ToDictionary())
            {
                Status = StatusCodes.Status400BadRequest,
                Title = validation.Message
            },
            validation.Code),
        AppException expected => WithCode(
            new ProblemDetails { Status = StatusOf(expected), Title = expected.Message },
            expected.Code),
        DomainException => new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = exception.Message
        },
        // A body the server could not read: too large, cut short, malformed.
        BadHttpRequestException badRequest => new ProblemDetails
        {
            Status = badRequest.StatusCode,
            Title = "The request could not be read."
        },
        _ => new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred."
        }
    };

    private static int StatusOf(AppException exception) => exception switch
    {
        BadRequestException => StatusCodes.Status400BadRequest,
        UnauthorizedException => StatusCodes.Status401Unauthorized,
        ForbiddenException => StatusCodes.Status403Forbidden,
        NotFoundException => StatusCodes.Status404NotFound,
        ConflictException => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError
    };

    private static ProblemDetails WithCode(ProblemDetails problem, string code)
    {
        problem.Extensions["code"] = code;

        return problem;
    }
}
