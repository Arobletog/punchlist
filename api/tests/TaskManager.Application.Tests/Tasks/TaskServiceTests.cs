using NSubstitute;
using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Application.Tasks;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Tests.Tasks;

public class TaskServiceTests
{
    private static readonly DateTime Now = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid CurrentUserId = Guid.NewGuid();
    private static readonly Guid OtherUserId = Guid.NewGuid();

    private readonly ITaskRepository _tasks = Substitute.For<ITaskRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly TaskService _sut;

    public TaskServiceTests()
    {
        _currentUser.UserId.Returns(CurrentUserId);
        _clock.UtcNow.Returns(Now);
        _clock.Today.Returns(DateOnly.FromDateTime(Now));

        _sut = new TaskService(
            _tasks,
            _unitOfWork,
            _currentUser,
            new CreateTaskRequestValidator(_clock),
            new UpdateTaskRequestValidator());
    }

    [Fact]
    public async Task ListAsync_ReturnsOnlyCurrentUsersTasks_WithRequestedFilter()
    {
        var task = ExistingTask(CurrentUserId);
        _tasks.ListByOwnerAsync(CurrentUserId, TaskItemStatus.Pending, Arg.Any<CancellationToken>())
            .Returns([task]);

        var result = await _sut.ListAsync(TaskItemStatus.Pending, TestContext.Current.CancellationToken);

        result.ShouldHaveSingleItem().Id.ShouldBe(task.Id);
    }

    [Fact]
    public async Task GetAsync_WhenTaskIsOwnedByCurrentUser_ReturnsTask()
    {
        var task = ExistingTask(CurrentUserId);

        var result = await _sut.GetAsync(task.Id, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Title.ShouldBe(task.Title);
    }

    [Fact]
    public async Task GetAsync_WhenTaskDoesNotExist_ReturnsNotFound()
    {
        var result = await _sut.GetAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(TaskErrors.NotFound);
    }

    [Fact]
    public async Task GetAsync_WhenTaskBelongsToAnotherUser_ReturnsNotFound()
    {
        var task = ExistingTask(OtherUserId);

        var result = await _sut.GetAsync(task.Id, TestContext.Current.CancellationToken);

        result.Error.ShouldBe(TaskErrors.NotFound);
    }

    [Fact]
    public async Task CreateAsync_WithValidRequest_PersistsTaskForCurrentUser()
    {
        var request = new CreateTaskRequest("Write report", "Quarterly numbers", new DateOnly(2026, 2, 1));

        var result = await _sut.CreateAsync(request, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Title.ShouldBe("Write report");
        result.Value.Status.ShouldBe(TaskItemStatus.Pending);
        _tasks.Received(1).Add(Arg.Is<TaskItem>(task => task.OwnerId == CurrentUserId && task.Title == "Write report"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAsync_WithEmptyTitle_ReturnsValidationErrorAndDoesNotPersist()
    {
        var result = await _sut.CreateAsync(new CreateTaskRequest("", null, null), TestContext.Current.CancellationToken);

        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.ShouldContainKey(nameof(CreateTaskRequest.Title));
        _tasks.DidNotReceive().Add(Arg.Any<TaskItem>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAsync_WithDueDateInThePast_ReturnsValidationError()
    {
        var request = new CreateTaskRequest("Title", null, new DateOnly(2026, 1, 13));

        var result = await _sut.CreateAsync(request, TestContext.Current.CancellationToken);

        result.Error!.ValidationErrors!.ShouldContainKey(nameof(CreateTaskRequest.DueDate));
    }

    [Fact]
    public async Task CreateAsync_WithDueDateOfYesterdayInUtc_IsAcceptedForUsersInEarlierTimeZones()
    {
        var request = new CreateTaskRequest("Title", null, new DateOnly(2026, 1, 14));

        var result = await _sut.CreateAsync(request, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateAsync_WithValidRequest_UpdatesAndPersistsTask()
    {
        var task = ExistingTask(CurrentUserId);
        var request = new UpdateTaskRequest("Updated", "New description", TaskItemStatus.Completed, null);

        var result = await _sut.UpdateAsync(task.Id, request, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Title.ShouldBe("Updated");
        result.Value.Status.ShouldBe(TaskItemStatus.Completed);
        task.Status.ShouldBe(TaskItemStatus.Completed);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsync_AllowsKeepingAnOverdueDueDate()
    {
        var task = ExistingTask(CurrentUserId);
        var request = new UpdateTaskRequest("Updated", null, TaskItemStatus.InProgress, new DateOnly(2025, 12, 1));

        var result = await _sut.UpdateAsync(task.Id, request, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateAsync_WithInvalidRequest_ReturnsValidationError()
    {
        var task = ExistingTask(CurrentUserId);
        var request = new UpdateTaskRequest(new string('a', TaskItem.TitleMaxLength + 1), null, (TaskItemStatus)42, null);

        var result = await _sut.UpdateAsync(task.Id, request, TestContext.Current.CancellationToken);

        result.Error!.Type.ShouldBe(ErrorType.Validation);
        result.Error.ValidationErrors!.Keys.ShouldBe(
            [nameof(UpdateTaskRequest.Title), nameof(UpdateTaskRequest.Status)],
            ignoreOrder: true);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateAsync_WhenTaskBelongsToAnotherUser_ReturnsNotFoundAndLeavesTaskUntouched()
    {
        var task = ExistingTask(OtherUserId);
        var request = new UpdateTaskRequest("Hacked", null, TaskItemStatus.Completed, null);

        var result = await _sut.UpdateAsync(task.Id, request, TestContext.Current.CancellationToken);

        result.Error.ShouldBe(TaskErrors.NotFound);
        task.Title.ShouldBe("Existing task");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteAsync_WhenTaskIsOwnedByCurrentUser_RemovesTask()
    {
        var task = ExistingTask(CurrentUserId);

        var result = await _sut.DeleteAsync(task.Id, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _tasks.Received(1).Remove(task);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteAsync_WhenTaskBelongsToAnotherUser_ReturnsNotFoundAndDoesNotRemove()
    {
        var task = ExistingTask(OtherUserId);

        var result = await _sut.DeleteAsync(task.Id, TestContext.Current.CancellationToken);

        result.Error.ShouldBe(TaskErrors.NotFound);
        _tasks.DidNotReceive().Remove(Arg.Any<TaskItem>());
    }

    private TaskItem ExistingTask(Guid ownerId)
    {
        var task = TaskItem.Create(ownerId, "Existing task", "Description", null);
        _tasks.GetByIdAsync(task.Id, Arg.Any<CancellationToken>()).Returns(task);
        return task;
    }
}
