using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Shouldly;
using TaskManager.Api.Controllers;
using TaskManager.Application.Common;
using TaskManager.Application.Tasks;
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
    public async Task Get_WhenTaskExists_ReturnsOk()
    {
        _service.GetAsync(Task.Id, Arg.Any<CancellationToken>()).Returns(Task);

        var result = await _sut.Get(Task.Id, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(Task);
    }

    [Fact]
    public async Task Get_WhenTaskIsMissing_ReturnsNotFoundProblem()
    {
        _service.GetAsync(Task.Id, Arg.Any<CancellationToken>()).Returns(TaskErrors.NotFound);

        var result = await _sut.Get(Task.Id, TestContext.Current.CancellationToken);

        var problem = ShouldBeProblem(result, StatusCodes.Status404NotFound);
        problem.Extensions["code"].ShouldBe("task.not_found");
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
    public async Task Create_WithInvalidRequest_ReturnsValidationProblemWithFieldErrors()
    {
        var request = new CreateTaskRequest("", null, null);
        var errors = new Dictionary<string, string[]> { ["Title"] = ["'Title' must not be empty."] };
        _service.CreateAsync(request, Arg.Any<CancellationToken>()).Returns(Error.Validation(errors));

        var result = await _sut.Create(request, TestContext.Current.CancellationToken);

        var problem = ShouldBeProblem(result, StatusCodes.Status400BadRequest);
        problem.ShouldBeOfType<ValidationProblemDetails>().Errors.ShouldContainKey("Title");
    }

    [Fact]
    public async Task Update_WhenTaskExists_ReturnsOkWithUpdatedTask()
    {
        var request = new UpdateTaskRequest("Write report", null, TaskItemStatus.Completed, null);
        _service.UpdateAsync(Task.Id, request, Arg.Any<CancellationToken>()).Returns(Task);

        var result = await _sut.Update(Task.Id, request, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<OkObjectResult>().Value.ShouldBe(Task);
    }

    [Fact]
    public async Task Update_WhenTaskIsMissing_ReturnsNotFoundProblem()
    {
        var request = new UpdateTaskRequest("Write report", null, TaskItemStatus.Completed, null);
        _service.UpdateAsync(Task.Id, request, Arg.Any<CancellationToken>()).Returns(TaskErrors.NotFound);

        var result = await _sut.Update(Task.Id, request, TestContext.Current.CancellationToken);

        ShouldBeProblem(result, StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task Delete_WhenTaskExists_ReturnsNoContent()
    {
        _service.DeleteAsync(Task.Id, Arg.Any<CancellationToken>()).Returns(Result.Success());

        var result = await _sut.Delete(Task.Id, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<NoContentResult>();
    }

    [Fact]
    public async Task Delete_WhenTaskIsMissing_ReturnsNotFoundProblem()
    {
        _service.DeleteAsync(Task.Id, Arg.Any<CancellationToken>()).Returns(Result.Failure(TaskErrors.NotFound));

        var result = await _sut.Delete(Task.Id, TestContext.Current.CancellationToken);

        ShouldBeProblem(result, StatusCodes.Status404NotFound);
    }

    private static ProblemDetails ShouldBeProblem(IActionResult result, int expectedStatusCode)
    {
        var objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(expectedStatusCode);

        var problem = objectResult.Value.ShouldBeAssignableTo<ProblemDetails>()!;
        problem.Status.ShouldBe(expectedStatusCode);
        return problem;
    }
}
