using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using Shouldly;
using TaskManager.Application.Features.Auth.Models;
using TaskManager.Application.Features.Users.Models;

namespace TaskManager.Api.Tests.Integration;

public sealed class AuthEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = ApiFactory.Password;

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Status_IsPublic()
    {
        var response = await _client.GetAsync("/api/status", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Register_CreatesAnUnconfirmedAccount_EmailsALink_AndReturnsNoToken()
    {
        var email = NewEmail();

        var response = await RegisterAsync(email);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.ShouldNotContain("accessToken");
        body.ShouldNotContain("password", Case.Insensitive);
        var user = await response.Content.ReadFromJsonAsync<UserDto>(ApiFactory.Json, TestContext.Current.CancellationToken);
        user!.IsEmailConfirmed.ShouldBeFalse();

        var message = factory.Emails.SentTo(email).ShouldHaveSingleItem();
        message.TextBody.ShouldContain($"/confirm-email?userId={user.Id}&token=");
    }

    [Fact]
    public async Task Login_IsRefusedUntilTheEmailIsConfirmed_ThenWorks()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var beforeConfirming = await LoginAsync(email);
        beforeConfirming.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var problem = await beforeConfirming.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        problem!.Extensions["code"]!.ToString().ShouldBe("auth.email_not_confirmed");

        var confirm = await _client.PostAsJsonAsync(
            "/api/auth/confirm-email", factory.Emails.ConfirmationRequestFor(email), TestContext.Current.CancellationToken);
        confirm.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var afterConfirming = await LoginAsync(email);
        afterConfirming.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = await afterConfirming.Content.ReadFromJsonAsync<AuthResponse>(ApiFactory.Json, TestContext.Current.CancellationToken);
        auth!.User.IsEmailConfirmed.ShouldBeTrue();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/users/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var me = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        me.StatusCode.ShouldBe(HttpStatusCode.OK);
        var profile = await me.Content.ReadFromJsonAsync<UserDto>(ApiFactory.Json, TestContext.Current.CancellationToken);
        profile!.Email.ShouldBe(email);
        profile.FullName.ShouldBe("Jane Doe");
    }

    [Fact]
    public async Task ConfirmEmail_WithAForgedToken_IsRejectedAndTheAccountStaysLocked()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var forged = factory.Emails.ConfirmationRequestFor(email) with { Token = "forged-token" };

        var response = await _client.PostAsJsonAsync("/api/auth/confirm-email", forged, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await LoginAsync(email)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ConfirmEmail_CanBeOpenedTwice()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var request = factory.Emails.ConfirmationRequestFor(email);

        (await _client.PostAsJsonAsync("/api/auth/confirm-email", request, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
        var second = await _client.PostAsJsonAsync("/api/auth/confirm-email", request, TestContext.Current.CancellationToken);

        second.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ResendConfirmation_SendsANewLink_AndTheOldOneStopsWorking()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var firstLink = factory.Emails.ConfirmationRequestFor(email);

        var resend = await _client.PostAsJsonAsync("/api/auth/resend-confirmation", new ResendConfirmationRequest(email), TestContext.Current.CancellationToken);
        resend.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        factory.Emails.SentTo(email).Count.ShouldBe(2);
        var secondLink = factory.Emails.ConfirmationRequestFor(email);

        (await _client.PostAsJsonAsync("/api/auth/confirm-email", firstLink, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await _client.PostAsJsonAsync("/api/auth/confirm-email", secondLink, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ResendConfirmation_ForAnUnknownEmail_AnswersTheSameAndSendsNothing()
    {
        var email = NewEmail();

        var response = await _client.PostAsJsonAsync(
            "/api/auth/resend-confirmation", new ResendConfirmationRequest(email), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        factory.Emails.SentTo(email).ShouldBeEmpty();
    }

    [Fact]
    public async Task Register_WithDuplicateEmail_ReturnsConflict()
    {
        var email = NewEmail();
        (await RegisterAsync(email)).EnsureSuccessStatusCode();

        var response = await RegisterAsync(email);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Register_WithWeakPassword_ReturnsValidationProblem()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest("weak@example.com", "Jane Doe", "weak"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(TestContext.Current.CancellationToken);
        problem!.Errors.ShouldContainKey("Password");
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsUnauthorized()
    {
        var user = await factory.CreateAuthenticatedClientAsync();

        var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(user.Email, "Wrong123"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("/api/users/me")]
    [InlineData("/api/users")]
    [InlineData("/api/tasks")]
    public async Task ProtectedEndpoints_WithoutToken_ReturnUnauthorized(string url)
    {
        var response = await _client.GetAsync(url, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ProtectedEndpoints_WithTamperedToken_ReturnUnauthorized()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/tasks");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "not.a.valid-token");

        var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static string NewEmail() => $"jane-{Guid.NewGuid():N}@example.com";

    private Task<HttpResponseMessage> RegisterAsync(string email) =>
        _client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, "Jane Doe", Password));

    private Task<HttpResponseMessage> LoginAsync(string email) =>
        _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, Password));
}
