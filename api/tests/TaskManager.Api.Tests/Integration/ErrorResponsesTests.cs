using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using TaskManager.Application.Features.Auth.Interfaces;
using TaskManager.Application.Features.Auth.Models;
using TaskManager.Application.Features.Tasks.Models;
using TaskManager.Application.Features.Users.Models;
using TaskManager.Domain.Enums;

namespace TaskManager.Api.Tests.Integration;

/// <summary>
/// Every failure, wherever it comes from, reaches the client as problem JSON. The failures of a use
/// case also carry the <c>code</c> the web app reacts to.
/// </summary>
public sealed class ErrorResponsesTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task ATaskOfSomeoneElse_IsReportedAsNotFound()
    {
        var owner = (await factory.CreateAuthenticatedClientAsync()).Client;
        var intruder = (await factory.CreateAuthenticatedClientAsync()).Client;
        var created = await owner.PostAsJsonAsync(
            "/api/tasks", new CreateTaskRequest("Private task", null, null), TestContext.Current.CancellationToken);
        var task = await created.Content.ReadFromJsonAsync<TaskDto>(ApiFactory.Json, TestContext.Current.CancellationToken);

        var response = await intruder.GetAsync($"/api/tasks/{task!.Id}", TestContext.Current.CancellationToken);

        await response.ShouldBeProblemAsync(HttpStatusCode.NotFound, "task.not_found");
    }

    [Fact]
    public async Task AnInvalidTask_IsReportedPerField()
    {
        var client = (await factory.CreateAuthenticatedClientAsync()).Client;

        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest("", null, null), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken);
        problem!.Extensions["code"]!.ToString().ShouldBe("validation_failed");
        problem.Errors.Keys.ShouldBe([nameof(CreateTaskRequest.Title)]);
    }

    [Fact]
    public async Task ADuplicateEmail_AWrongPassword_AndDeletingYourself_EachHaveTheirCode()
    {
        var admin = await factory.CreateAdminClientAsync();
        var anonymous = factory.CreateClient();

        var duplicate = await anonymous.PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest(admin.Email, "Jane Doe", ApiFactory.Password), TestContext.Current.CancellationToken);
        var wrongPassword = await anonymous.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest(admin.Email, "Wrong123"), TestContext.Current.CancellationToken);
        var deleteSelf = await admin.Client.DeleteAsync($"/api/users/{admin.Id}", TestContext.Current.CancellationToken);
        var changeOwnEmail = await admin.Client.PutAsJsonAsync(
            $"/api/users/{admin.Id}",
            new UpdateUserRequest("typo@example.com", "Admin", UserRole.Admin, null),
            ApiFactory.Json,
            TestContext.Current.CancellationToken);

        await duplicate.ShouldBeProblemAsync(HttpStatusCode.Conflict, "auth.email_taken");
        await wrongPassword.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.invalid_credentials");
        await deleteSelf.ShouldBeProblemAsync(HttpStatusCode.Conflict, "user.cannot_delete_self");
        await changeOwnEmail.ShouldBeProblemAsync(HttpStatusCode.Conflict, "user.cannot_change_own_email");
    }

    [Fact]
    public async Task ARequestWithoutAToken_AndAnUnknownAddress_AlsoAnswerWithProblemJson()
    {
        var anonymous = factory.CreateClient();

        var noToken = await anonymous.GetAsync("/api/tasks", TestContext.Current.CancellationToken);
        var unknown = await anonymous.GetAsync("/api/no-such-thing", TestContext.Current.CancellationToken);

        noToken.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        noToken.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        unknown.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task AnUnexpectedFailure_IsA500ThatSaysNothingAboutTheCause()
    {
        var broken = Substitute.For<IAuthService>();
        broken.LoginAsync(Arg.Any<LoginRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("connection string: secret detail"));
        var client = factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddScoped(_ => broken)))
            .CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/login", new LoginRequest("jane@example.com", ApiFactory.Password), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("secret detail");
    }
}
