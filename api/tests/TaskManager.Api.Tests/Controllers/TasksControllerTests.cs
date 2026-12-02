using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;
using TaskManager.Api.Controllers;
using TaskManager.Application.Features.Tasks.Interfaces;
using TaskManager.Application.Features.Tasks.Models;
using TaskManager.Domain.Enums;

namespace TaskManager.Api.Tests.Controllers;

public class TasksControllerTests
{
    private static readonly TaskDto Task = new(
        Guid.NewGuid(), "Write report", null, TaskItemStatus.Pending, null, DateTime.UtcNow, DateTime.UtcNow);

    private readonly ITaskService _service = Substitute.For<ITaskService>();
    private readonly TasksController _sut;

    public TasksControllerTests() => _sut = new TasksController(_service);

    [Fact]
    public async Task List_ReturnsOkWithTasks_AndForwardsStatusFilter()
    {
        _service.ListAsync(TaskItemStatus.Pending, Arg.Any<CancellationToken>()).Returns([Task]);

        var result = await _sut.List(TaskItemStatus.Pending, TestContext.Current.CancellationToken);

        var ok = result.ShouldBeOfType<OkObjectResult>();
        ok.Value.ShouldBeAssignableTo<IReadOnlyList<TaskDto>>()!.ShouldHaveSingleItem().ShouldBe(Task);
    }

    [Fact]
    public async Task Get_ReturnsOkWithTheTask()
    {
        _service.GetAsync(Task.Id, Arg.Any<CancellationToken>()).Returns(Task);

        var result = await _sut.Get(Task.Id, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(Task);
    }

    [Fact]
    public async Task Create_WithValidRequest_ReturnsCreatedPointingAtTheNewTask()
    {
        var request = new CreateTaskRequest("Write report", null, null);
        _service.CreateAsync(request, Arg.Any<CancellationToken>()).Returns(Task);

        var result = await _sut.Create(request, TestContext.Current.CancellationToken);

        var created = result.ShouldBeOfType<CreatedAtActionResult>();
        created.ActionName.ShouldBe(nameof(TasksController.Get));
        created.RouteValues!["id"].ShouldBe(Task.Id);
        created.Value.ShouldBe(Task);
    }

    [Fact]
    public async Task Update_ReturnsOkWithTheUpdatedTask()
    {
        var request = new UpdateTaskRequest("Write report", null, TaskItemStatus.Completed, null);
        _service.UpdateAsync(Task.Id, request, Arg.Any<CancellationToken>()).Returns(Task);

        var result = await _sut.Update(Task.Id, request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(Task);
    }

    [Fact]
    public async Task Delete_ReturnsNoContent()
    {
        var result = await _sut.Delete(Task.Id, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<NoContentResult>();
        await _service.Received(1).DeleteAsync(Task.Id, Arg.Any<CancellationToken>());
    }
}
