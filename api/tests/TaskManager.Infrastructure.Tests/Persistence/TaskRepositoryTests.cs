using Microsoft.EntityFrameworkCore;
using Shouldly;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;
using TaskManager.Infrastructure.Persistence;
using TaskManager.Infrastructure.Persistence.Repositories;

namespace TaskManager.Infrastructure.Tests.Persistence;

public sealed class TaskRepositoryTests : IDisposable
{
    private readonly SqliteDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Add_ThenGetById_RoundTripsAllFields()
    {
        var owner = await _database.AddUserAsync();
        var task = TaskItem.Create(owner.Id, "Write report", "Quarterly numbers", new DateOnly(2026, 2, 1));
        task.ChangeStatus(TaskItemStatus.InProgress);
        await SaveAsync(task);

        await using var context = _database.CreateContext();
        var loaded = await new TaskRepository(context).GetByIdAsync(task.Id, TestContext.Current.CancellationToken);

        loaded.ShouldNotBeNull();
        loaded.Title.ShouldBe("Write report");
        loaded.Description.ShouldBe("Quarterly numbers");
        loaded.Status.ShouldBe(TaskItemStatus.InProgress);
        loaded.DueDate.ShouldBe(new DateOnly(2026, 2, 1));
        loaded.OwnerId.ShouldBe(owner.Id);
    }

    [Fact]
    public async Task GetById_WhenTaskDoesNotExist_ReturnsNull()
    {
        await using var context = _database.CreateContext();

        var loaded = await new TaskRepository(context).GetByIdAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        loaded.ShouldBeNull();
    }

    [Fact]
    public async Task ListByOwner_ReturnsOnlyThatOwnersTasks()
    {
        var owner = await _database.AddUserAsync("owner@example.com");
        var other = await _database.AddUserAsync("other@example.com");
        await SaveAsync(
            TaskItem.Create(owner.Id, "Mine", null, null),
            TaskItem.Create(other.Id, "Not mine", null, null));

        await using var context = _database.CreateContext();
        var tasks = await new TaskRepository(context).ListByOwnerAsync(owner.Id, null, TestContext.Current.CancellationToken);

        tasks.ShouldHaveSingleItem().Title.ShouldBe("Mine");
    }

    [Fact]
    public async Task ListByOwner_WithStatus_FiltersByStatus()
    {
        var owner = await _database.AddUserAsync();
        var completed = TaskItem.Create(owner.Id, "Done", null, null);
        completed.ChangeStatus(TaskItemStatus.Completed);
        await SaveAsync(completed, TaskItem.Create(owner.Id, "To do", null, null));

        await using var context = _database.CreateContext();
        var tasks = await new TaskRepository(context)
            .ListByOwnerAsync(owner.Id, TaskItemStatus.Completed, TestContext.Current.CancellationToken);

        tasks.ShouldHaveSingleItem().Title.ShouldBe("Done");
    }

    [Fact]
    public async Task ListByOwner_OrdersByDueDateThenNewest_WithUndatedTasksLast()
    {
        var owner = await _database.AddUserAsync();
        await SaveAsync(
            TaskItem.Create(owner.Id, "No date, older", null, null),
            TaskItem.Create(owner.Id, "Due later", null, new DateOnly(2026, 3, 1)),
            TaskItem.Create(owner.Id, "Due sooner", null, new DateOnly(2026, 2, 1)));
        _database.Clock.Advance(TimeSpan.FromHours(1));
        await SaveAsync(TaskItem.Create(owner.Id, "No date, newer", null, null));

        await using var context = _database.CreateContext();
        var tasks = await new TaskRepository(context).ListByOwnerAsync(owner.Id, null, TestContext.Current.CancellationToken);

        tasks.Select(task => task.Title).ShouldBe(["Due sooner", "Due later", "No date, newer", "No date, older"]);
    }

    [Fact]
    public async Task UpdatingATrackedTask_PersistsChangesOnSave()
    {
        var owner = await _database.AddUserAsync();
        var task = TaskItem.Create(owner.Id, "Old title", null, null);
        await SaveAsync(task);

        await using (var context = _database.CreateContext())
        {
            var tracked = await new TaskRepository(context).GetByIdAsync(task.Id, TestContext.Current.CancellationToken);
            tracked!.UpdateDetails("New title", "Details", null);
            await new UnitOfWork(context).SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var verifyContext = _database.CreateContext();
        var reloaded = await verifyContext.Tasks.SingleAsync(saved => saved.Id == task.Id, TestContext.Current.CancellationToken);
        reloaded.Title.ShouldBe("New title");
        reloaded.Description.ShouldBe("Details");
    }

    [Fact]
    public async Task Remove_DeletesTheTask()
    {
        var owner = await _database.AddUserAsync();
        var task = TaskItem.Create(owner.Id, "To delete", null, null);
        await SaveAsync(task);

        await using (var context = _database.CreateContext())
        {
            var repository = new TaskRepository(context);
            var tracked = await repository.GetByIdAsync(task.Id, TestContext.Current.CancellationToken);
            repository.Remove(tracked!);
            await new UnitOfWork(context).SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var verifyContext = _database.CreateContext();
        (await verifyContext.Tasks.AnyAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task Add_WithUnknownOwner_IsRejectedByForeignKey()
    {
        var orphan = TaskItem.Create(Guid.NewGuid(), "Orphan", null, null);

        await Should.ThrowAsync<DbUpdateException>(() => SaveAsync(orphan));
    }

    private async Task SaveAsync(params TaskItem[] tasks)
    {
        await using var context = _database.CreateContext();
        var repository = new TaskRepository(context);

        foreach (var task in tasks)
        {
            repository.Add(task);
        }

        await new UnitOfWork(context).SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
