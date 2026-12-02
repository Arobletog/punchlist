using System.Net;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace TaskManager.Api.Tests.Integration;

internal static class ProblemAssertions
{
    /// <summary>Checks the status and the stable <c>code</c> the web app reacts to.</summary>
    public static async Task<ProblemDetails> ShouldBeProblemAsync(
        this HttpResponseMessage response,
        HttpStatusCode status,
        string code)
    {
        response.StatusCode.ShouldBe(status);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        problem.ShouldNotBeNull();
        problem.Extensions["code"]?.ToString().ShouldBe(code);

        return problem;
    }
}
