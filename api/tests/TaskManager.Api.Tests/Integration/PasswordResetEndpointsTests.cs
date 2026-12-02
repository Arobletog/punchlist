using System.Net;
using System.Net.Http.Json;
using Shouldly;
using TaskManager.Application.Auth;

namespace TaskManager.Api.Tests.Integration;

public sealed class PasswordResetEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string NewPassword = "BrandNew123";

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task ForgottenPassword_CanBeReplacedThroughTheEmailedLink()
    {
        var user = await factory.CreateAuthenticatedClientAsync();

        (await ForgotAsync(user.Email)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var (userId, token) = factory.Emails.ResetLinkFor(user.Email);

        (await ResetAsync(userId, token, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await LoginAsync(user.Email, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await LoginAsync(user.Email, ApiFactory.Password)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ResetLink_WorksOnlyOnce()
    {
        var user = await factory.CreateAuthenticatedClientAsync();
        await ForgotAsync(user.Email);
        var (userId, token) = factory.Emails.ResetLinkFor(user.Email);
        (await ResetAsync(userId, token, NewPassword)).EnsureSuccessStatusCode();

        var again = await ResetAsync(userId, token, "Another123");

        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await LoginAsync(user.Email, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ResetLink_IsReplacedByANewerOne()
    {
        var user = await factory.CreateAuthenticatedClientAsync();
        await ForgotAsync(user.Email);
        var first = factory.Emails.ResetLinkFor(user.Email);
        await ForgotAsync(user.Email);
        var second = factory.Emails.ResetLinkFor(user.Email);

        (await ResetAsync(first.UserId, first.Token, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ResetAsync(second.UserId, second.Token, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ForgedToken_ChangesNothing()
    {
        var user = await factory.CreateAuthenticatedClientAsync();
        await ForgotAsync(user.Email);
        var (userId, _) = factory.Emails.ResetLinkFor(user.Email);

        (await ResetAsync(userId, "forged-token", NewPassword)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await LoginAsync(user.Email, ApiFactory.Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task WeakNewPassword_IsRejected_AndTheLinkStillWorksAfterwards()
    {
        var user = await factory.CreateAuthenticatedClientAsync();
        await ForgotAsync(user.Email);
        var (userId, token) = factory.Emails.ResetLinkFor(user.Email);

        var weak = await ResetAsync(userId, token, "weak");
        weak.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await weak.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("NewPassword");

        (await ResetAsync(userId, token, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task UnknownEmail_GetsTheSameAnswer_AndNoEmail()
    {
        var email = $"nobody-{Guid.NewGuid():N}@example.com";

        (await ForgotAsync(email)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        factory.Emails.SentTo(email).ShouldBeEmpty();
    }

    [Fact]
    public async Task ResettingThePassword_AlsoConfirmsAnAccountThatNeverOpenedItsConfirmationLink()
    {
        var email = $"unconfirmed-{Guid.NewGuid():N}@example.com";
        (await _client.PostAsJsonAsync(
            "/api/auth/register", new RegisterRequest(email, "Jane Doe", ApiFactory.Password), TestContext.Current.CancellationToken))
            .EnsureSuccessStatusCode();
        (await LoginAsync(email, ApiFactory.Password)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await ForgotAsync(email);
        var (userId, token) = factory.Emails.ResetLinkFor(email);
        (await ResetAsync(userId, token, NewPassword)).EnsureSuccessStatusCode();

        (await LoginAsync(email, NewPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> ForgotAsync(string email) =>
        _client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest(email), TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> ResetAsync(Guid userId, string token, string password) =>
        _client.PostAsJsonAsync(
            "/api/auth/reset-password", new ResetPasswordRequest(userId, token, password), TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password), TestContext.Current.CancellationToken);
}
