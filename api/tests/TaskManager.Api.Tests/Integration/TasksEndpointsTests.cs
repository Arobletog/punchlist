using System.Net;
using System.Net.Http.Json;
using Shouldly;
using TaskManager.Application.Tasks;
using TaskManager.Domain.Enums;

namespace TaskManager.Api.Tests.Integration;

public sealed class TasksEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly DateOnly NextWeek = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));

    [Fact]
    public async Task FullCrudLifecycle_WorksForTheOwner()
    {
        var client = (await factory.CreateAuthenticatedClientAsync()).Client;

        // Create
        var createResponse = await client.PostAsJsonAsync(
            "/api/tasks", new CreateTaskRequest("Write report", "Quarterly numbers", NextWeek), TestContext.Current.CancellationToken);
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await ReadTaskAsync(createResponse);
        createResponse.Headers.Location!.AbsolutePath.ShouldBe($"/api/tasks/{created.Id}");
        created.Status.ShouldBe(TaskItemStatus.Pending);

        // Read
        var fetched = await client.GetFromJsonAsync<TaskDto>($"/api/tasks/{created.Id}", ApiFactory.Json, TestContext.Current.CancellationToken);
        fetched!.Title.ShouldBe("Write report");
        fetched.DueDate.ShouldBe(NextWeek);

        // Update
        var updateResponse = await client.PutAsJsonAsync(
            $"/api/tasks/{created.Id}",
            new UpdateTaskRequest("Write final report", null, TaskItemStatus.Completed, NextWeek),
            ApiFactory.Json, TestContext.Current.CancellationToken);
        updateResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await ReadTaskAsync(updateResponse);
        updated.Title.ShouldBe("Write final report");
        updated.Description.ShouldBeNull();
        updated.Status.ShouldBe(TaskItemStatus.Completed);

        // List with filter
        var completed = await client.GetFromJsonAsync<List<TaskDto>>("/api/tasks?status=Completed", ApiFactory.Json, TestContext.Current.CancellationToken);
        completed!.ShouldHaveSingleItem().Id.ShouldBe(created.Id);
        var pending = await client.GetFromJsonAsync<List<TaskDto>>("/api/tasks?status=Pending", ApiFactory.Json, TestContext.Current.CancellationToken);
        pending!.ShouldBeEmpty();

        // Delete
        (await client.DeleteAsync($"/api/tasks/{created.Id}", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync($"/api/tasks/{created.Id}", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Create_WithInvalidBody_ReturnsBadRequest()
    {
        var client = (await factory.CreateAuthenticatedClientAsync()).Client;

        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest("  ", null, null), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_WithUnknownStatus_ReturnsBadRequest()
    {
        var client = (await factory.CreateAuthenticatedClientAsync()).Client;
        var created = await CreateTaskAsync(client, "Task");

        var response = await client.PutAsJsonAsync(
            $"/api/tasks/{created.Id}", new { title = "Task", status = "Archived" }, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TasksOfAnotherUser_AreInvisibleAndCannotBeChanged()
    {
        var owner = (await factory.CreateAuthenticatedClientAsync()).Client;
        var intruder = (await factory.CreateAuthenticatedClientAsync()).Client;
        var task = await CreateTaskAsync(owner, "Private task");
        var update = new UpdateTaskRequest("Hacked", null, TaskItemStatus.Completed, null);

        (await intruder.GetFromJsonAsync<List<TaskDto>>("/api/tasks", ApiFactory.Json, TestContext.Current.CancellationToken))!.ShouldBeEmpty();
        (await intruder.GetAsync($"/api/tasks/{task.Id}", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await intruder.PutAsJsonAsync($"/api/tasks/{task.Id}", update, ApiFactory.Json, TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await intruder.DeleteAsync($"/api/tasks/{task.Id}", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var untouched = await owner.GetFromJsonAsync<TaskDto>($"/api/tasks/{task.Id}", ApiFactory.Json, TestContext.Current.CancellationToken);
        untouched!.Title.ShouldBe("Private task");
    }

    private static async Task<TaskDto> CreateTaskAsync(HttpClient client, string title)
    {
        var response = await client.PostAsJsonAsync("/api/tasks", new CreateTaskRequest(title, null, null));
        response.EnsureSuccessStatusCode();
        return await ReadTaskAsync(response);
    }

    private static async Task<TaskDto> ReadTaskAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<TaskDto>(ApiFactory.Json))!;
}
