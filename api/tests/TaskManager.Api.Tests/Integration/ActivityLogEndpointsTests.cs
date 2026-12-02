using System.Net;
using System.Net.Http.Json;
using Shouldly;
using TaskManager.Application.Activity;
using TaskManager.Application.Auth;
using TaskManager.Application.Tasks;
using TaskManager.Application.Users;
using TaskManager.Domain.Enums;

namespace TaskManager.Api.Tests.Integration;

public sealed class ActivityLogEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task ActivityLog_IsForAdministratorsOnly()
    {
        var user = await factory.CreateAuthenticatedClientAsync();

        (await factory.CreateClient().GetAsync("/api/activity-log")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await user.Client.GetAsync("/api/activity-log")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task WhatAUserDoes_ShowsUpInTheLog_WithoutAnyUseCaseLoggingIt()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();

        var created = await (await user.Client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest("Logged task", null, null)))
            .Content.ReadFromJsonAsync<TaskDto>(ApiFactory.Json);
        (await user.Client.PutAsJsonAsync(
            $"/api/tasks/{created!.Id}",
            new UpdateTaskRequest("Logged task", "Now with details", TaskItemStatus.InProgress, null),
            ApiFactory.Json)).EnsureSuccessStatusCode();
        (await user.Client.DeleteAsync($"/api/tasks/{created.Id}")).EnsureSuccessStatusCode();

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

        await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(user.Email, "Wrong123"));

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
            ApiFactory.Json)).EnsureSuccessStatusCode();

        var response = await admin.Client.GetAsync("/api/activity-log?action=Updated&entityType=User&pageSize=100");
        var body = await response.Content.ReadAsStringAsync();
        var log = await response.Content.ReadFromJsonAsync<PagedResult<ActivityLogDto>>(ApiFactory.Json);

        var entry = log!.Items.First(item => item.EntityId == user.Id && item.ActorId == admin.Id);
        entry.Changes.ShouldBe("name, password");
        body.ShouldNotContain("BrandNew123");
    }

    [Fact]
    public async Task ActivityLog_IsPaged_NewestFirst()
    {
        var admin = await factory.CreateAdminClientAsync();
        var user = await factory.CreateAuthenticatedClientAsync();
        foreach (var title in new[] { "One", "Two", "Three" })
        {
            (await user.Client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(title, null, null)))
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

        (await admin.Client.GetAsync($"/api/activity-log?{query}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static async Task<PagedResult<ActivityLogDto>> GetLogAsync(TestUser admin, string query) =>
        (await admin.Client.GetFromJsonAsync<PagedResult<ActivityLogDto>>($"/api/activity-log?{query}", ApiFactory.Json))!;
}
