using System.Net;
using Shouldly;
using TaskManager.Application.Common;
using TaskManager.Application.Features.Activity.Models;
using TaskManager.Application.Features.Auth.Models;
using TaskManager.Application.Features.Tasks.Models;
using TaskManager.Application.Features.Users.Models;
using TaskManager.Domain.Enums;

namespace TaskManager.Api.Tests.Integration;

public sealed class ActivityLogEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task ActivityLog_IsForAdministratorsOnly()
    {
        var user = await factory.CreateAuthenticatedClientAsync();

        (await factory.CreateClient().GetAsync("/api/activity-log", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await user.Client.GetAsync("/api/activity-log", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task WhatAUserDoes_ShowsUpInTheLog_WithoutAnyUseCaseLoggingIt()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();

        var createResponse = await user.Client.PostAsJsonAsync(
            "/api/tasks", new CreateTaskRequest("Logged task", null, null), TestContext.Current.CancellationToken);
        var created = await createResponse.Content.ReadFromJsonAsync<TaskDto>(
            ApiFactory.Json, TestContext.Current.CancellationToken);
        (await user.Client.PutAsJsonAsync(
            $"/api/tasks/{created!.Id}",
            new UpdateTaskRequest("Logged task", "Now with details", TaskItemStatus.InProgress, null),
            ApiFactory.Json, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
        (await user.Client.DeleteAsync($"/api/tasks/{created.Id}", TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();

        var log = await GetLogAsync(admin, "entityType=Task&pageSize=100");
        var mine = log.Items.Where(entry => entry.EntityId == created.Id).ToList();

        mine.Select(entry => entry.Action).ShouldBe(
            [ActivityAction.Deleted, ActivityAction.Updated, ActivityAction.Created]);
        mine.ShouldAllBe(entry => entry.ActorId == user.Id && entry.ActorName == user.Email);
        mine.Single(entry => entry.Action == ActivityAction.Updated).Changes.ShouldBe("description, status");
    }

    [Fact]
    public async Task Registration_Confirmation_AndSignIn_AreLogged()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();

        var log = await GetLogAsync(admin, "entityType=User&pageSize=100");
        var mine = log.Items.Where(entry => entry.EntityId == user.Id).ToList();

        mine.Select(entry => entry.Action).ShouldBe(
            [ActivityAction.SignedIn, ActivityAction.Updated, ActivityAction.Created]);
        mine.Single(entry => entry.Action == ActivityAction.Updated).Changes.ShouldBe("email confirmation");
        mine.Single(entry => entry.Action == ActivityAction.Created).ActorId.ShouldBeNull();
        mine.Single(entry => entry.Action == ActivityAction.SignedIn).ActorName.ShouldBe(user.Email);
    }

    [Fact]
    public async Task AFailedSignIn_IsNotLoggedAsASignIn()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();

        await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(user.Email, "Wrong123"), TestContext.Current.CancellationToken);

        var log = await GetLogAsync(admin, "action=SignedIn&pageSize=100");
        log.Items.Count(entry => entry.EntityId == user.Id).ShouldBe(1);
    }

    [Fact]
    public async Task AdministrativeChanges_AreAttributedToTheAdministrator_AndNeverContainThePassword()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();

        (await admin.Client.PutAsJsonAsync(
            $"/api/users/{user.Id}",
            new UpdateUserRequest(user.Email, "Renamed", UserRole.User, "BrandNew123"),
            ApiFactory.Json, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();

        var response = await admin.Client.GetAsync("/api/activity-log?action=Updated&entityType=User&pageSize=100", TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var log = await response.Content.ReadFromJsonAsync<PagedResult<ActivityLogDto>>(ApiFactory.Json, TestContext.Current.CancellationToken);

        var entry = log!.Items.First(item => item.EntityId == user.Id && item.ActorId == admin.Id);
        entry.Changes.ShouldBe("name, password");
        body.ShouldNotContain("BrandNew123");
    }

    [Fact]
    public async Task Entries_SayWhichBrowserAndDeviceWasUsed()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();
        user.Client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36");

        var response = await user.Client.PostAsJsonAsync(
            "/api/tasks", new CreateTaskRequest("From a phone", null, null), TestContext.Current.CancellationToken);
        var task = await response.Content.ReadFromJsonAsync<TaskDto>(ApiFactory.Json, TestContext.Current.CancellationToken);

        var log = await GetLogAsync(admin, "entityType=Task&pageSize=100");
        var entry = log.Items.Single(item => item.EntityId == task!.Id);
        entry.Browser.ShouldBe("Chrome 131");
        entry.OperatingSystem.ShouldBe("Android 14");
        entry.DeviceType.ShouldBe("Mobile");
        entry.UserAgent.ShouldStartWith("Mozilla/5.0 (Linux; Android 14");
    }

    [Fact]
    public async Task Entries_RecordTheAddressTheRequestCameFrom()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();

        var log = await GetLogAsync(admin, "action=SignedIn&pageSize=100");

        log.Items.First(item => item.EntityId == user.Id).IpAddress.ShouldBe(ApiFactory.RemoteAddress);
    }

    [Fact]
    public async Task ACallerCannotChooseTheirOwnAddress_ByAddingAForwardedHeader()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();
        user.Client.DefaultRequestHeaders.Add("X-Forwarded-For", "8.8.8.8");

        var task = await CreateTaskAsync(user.Client, "Spoofed");

        // The caller is not one of the configured proxies, so what it claims is not believed.
        (await FindEntryAsync(admin, task)).IpAddress.ShouldBe(ApiFactory.RemoteAddress);
    }

    [Fact]
    public async Task BehindATrustedProxy_TheEntryHasTheVisitorsAddress_NotTheProxys()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();

        // The same API, now told that requests arrive through a proxy at the test address.
        await using var behindProxy = factory.WithWebHostBuilder(
            builder => builder.UseSetting("ClientInfo:KnownProxies:0", ApiFactory.RemoteAddress));
        var client = behindProxy.CreateClient();
        client.DefaultRequestHeaders.Authorization = user.Client.DefaultRequestHeaders.Authorization;
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.99");

        var task = await CreateTaskAsync(client, "Through the proxy");

        (await FindEntryAsync(admin, task)).IpAddress.ShouldBe("203.0.113.99");
    }

    [Fact]
    public async Task BehindAProxyThatReportsTheCountry_TheEntryHasTheCountry()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();

        await using var behindCdn = factory.WithWebHostBuilder(
            builder => builder.UseSetting("ClientInfo:CountryHeader", "CF-IPCountry"));
        var client = behindCdn.CreateClient();
        client.DefaultRequestHeaders.Authorization = user.Client.DefaultRequestHeaders.Authorization;
        client.DefaultRequestHeaders.Add("CF-IPCountry", "CR");

        var task = await CreateTaskAsync(client, "From Costa Rica");

        (await FindEntryAsync(admin, task)).CountryCode.ShouldBe("CR");
    }

    [Fact]
    public async Task ActivityLog_IsPaged_NewestFirst()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();
        foreach (var title in new[] { "One", "Two", "Three" })
        {
            (await user.Client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(title, null, null), TestContext.Current.CancellationToken))
                .EnsureSuccessStatusCode();
        }

        var firstPage = await GetLogAsync(admin, "pageSize=2");
        var secondPage = await GetLogAsync(admin, "pageSize=2&page=2");

        firstPage.Items.Count.ShouldBe(2);
        firstPage.Page.ShouldBe(1);
        firstPage.TotalCount.ShouldBeGreaterThan(3);
        firstPage.TotalPages.ShouldBe((int)Math.Ceiling(firstPage.TotalCount / 2.0));
        firstPage.Items[0].OccurredAt.ShouldBeGreaterThanOrEqualTo(firstPage.Items[1].OccurredAt);
        secondPage.Items.Select(entry => entry.Id).ShouldNotContain(firstPage.Items[0].Id);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=1000")]
    [InlineData("action=Exploded")]
    public async Task ActivityLog_WithAnInvalidQuery_ReturnsBadRequest(string query)
    {
        var admin = await factory.CreateAdminClientAsync();

        (await admin.Client.GetAsync($"/api/activity-log?{query}", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static async Task<TaskDto> CreateTaskAsync(HttpClient client, string title)
    {
        var response = await client.PostAsJsonAsync(
            "/api/tasks", new CreateTaskRequest(title, null, null), TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<TaskDto>(ApiFactory.Json, TestContext.Current.CancellationToken))!;
    }

    private static async Task<ActivityLogDto> FindEntryAsync(TestUser admin, TaskDto task) =>
        (await GetLogAsync(admin, "entityType=Task&pageSize=100")).Items.Single(item => item.EntityId == task.Id);

    private static async Task<PagedResult<ActivityLogDto>> GetLogAsync(TestUser admin, string query) =>
        (await admin.Client.GetFromJsonAsync<PagedResult<ActivityLogDto>>($"/api/activity-log?{query}", ApiFactory.Json))!;
}
