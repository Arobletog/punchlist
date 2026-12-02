using Microsoft.EntityFrameworkCore;
using Shouldly;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;
using TaskManager.Infrastructure.Persistence;

namespace TaskManager.Infrastructure.Tests.Persistence;

/// <summary>
/// The audit fields are written by <see cref="AppDbContext"/> when changes are saved, never by the
/// entities or the use cases. These tests pin that behaviour for both auditable tables.
/// </summary>
public sealed class AuditStampingTests : IDisposable
{
    private static readonly DateTime Now = SqliteDatabase.Now;

    private readonly SqliteDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task SavingANewRecord_StampsWhoCreatedItAndWhen()
    {
        var author = await _database.AddUserAsync();
        _database.CurrentUser.UserIdOrNull = author.Id;

        var task = await AddTaskAsync(author.Id);

        var saved = await ReloadTaskAsync(task.Id);
        saved.CreatedAt.ShouldBe(Now);
        saved.CreatedBy.ShouldBe(author.Id);
        saved.ModifiedAt.ShouldBeNull();
        saved.ModifiedBy.ShouldBeNull();
    }

    [Fact]
    public async Task SavingAChangedRecord_StampsWhoModifiedItAndWhen_AndKeepsTheCreationStamps()
    {
        var author = await _database.AddUserAsync("author@example.com");
        var editor = await _database.AddUserAsync("editor@example.com");
        _database.CurrentUser.UserIdOrNull = author.Id;
        var task = await AddTaskAsync(author.Id);

        _database.Clock.Advance(TimeSpan.FromHours(3));
        _database.CurrentUser.UserIdOrNull = editor.Id;
        await using (var context = _database.CreateContext())
        {
            var tracked = await context.Tasks.SingleAsync(saved => saved.Id == task.Id, TestContext.Current.CancellationToken);
            tracked.ChangeStatus(TaskItemStatus.Completed);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var reloaded = await ReloadTaskAsync(task.Id);
        reloaded.ModifiedAt.ShouldBe(Now.AddHours(3));
        reloaded.ModifiedBy.ShouldBe(editor.Id);
        reloaded.CreatedAt.ShouldBe(Now);
        reloaded.CreatedBy.ShouldBe(author.Id);
    }

    [Fact]
    public async Task SavingARecordWhoseValuesDidNotChange_DoesNotStampAModification()
    {
        var author = await _database.AddUserAsync();
        var task = await AddTaskAsync(author.Id);

        _database.Clock.Advance(TimeSpan.FromHours(3));
        await using (var context = _database.CreateContext())
        {
            var tracked = await context.Tasks.SingleAsync(saved => saved.Id == task.Id, TestContext.Current.CancellationToken);
            tracked.ChangeStatus(tracked.Status);
            tracked.UpdateDetails(tracked.Title, tracked.Description, tracked.DueDate);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await ReloadTaskAsync(task.Id)).ModifiedAt.ShouldBeNull();
    }

    [Fact]
    public async Task SavingWithoutASignedInUser_StampsTheTimeAndLeavesTheAuthorEmpty()
    {
        // Self-registration and seeding both happen before anyone is signed in.
        var user = await _database.AddUserAsync();

        await using var context = _database.CreateContext();
        var saved = await context.Users.SingleAsync(stored => stored.Id == user.Id, TestContext.Current.CancellationToken);
        saved.CreatedAt.ShouldBe(Now);
        saved.CreatedBy.ShouldBeNull();
    }

    [Fact]
    public async Task UsersAreAuditedToo_IncludingChangesMadeByAnAdministrator()
    {
        var admin = await _database.AddUserAsync("admin@example.com");
        var user = await _database.AddUserAsync("user@example.com");

        _database.Clock.Advance(TimeSpan.FromDays(1));
        _database.CurrentUser.UserIdOrNull = admin.Id;
        await using (var context = _database.CreateContext())
        {
            var tracked = await context.Users.SingleAsync(stored => stored.Id == user.Id, TestContext.Current.CancellationToken);
            tracked.Rename("Renamed By Admin");
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var verifyContext = _database.CreateContext();
        var reloaded = await verifyContext.Users.SingleAsync(stored => stored.Id == user.Id, TestContext.Current.CancellationToken);
        reloaded.ModifiedAt.ShouldBe(Now.AddDays(1));
        reloaded.ModifiedBy.ShouldBe(admin.Id);
    }

    [Fact]
    public async Task TheSynchronousSave_StampsRecordsAsWell()
    {
        var user = User.Create("sync@example.com", "Sync User", "hashed");

        await using (var context = _database.CreateContext())
        {
            context.Users.Add(user);
            context.SaveChanges();
        }

        await using var verifyContext = _database.CreateContext();
        (await verifyContext.Users.SingleAsync(TestContext.Current.CancellationToken)).CreatedAt.ShouldBe(Now);
    }

    [Fact]
    public async Task OneSave_StampsEveryRecordInIt()
    {
        var author = await _database.AddUserAsync();
        _database.CurrentUser.UserIdOrNull = author.Id;

        await using (var context = _database.CreateContext())
        {
            context.Tasks.AddRange(
                TaskItem.Create(author.Id, "First", null, null),
                TaskItem.Create(author.Id, "Second", null, null));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var verifyContext = _database.CreateContext();
        var tasks = await verifyContext.Tasks.ToListAsync(TestContext.Current.CancellationToken);
        tasks.Count.ShouldBe(2);
        tasks.ShouldAllBe(task => task.CreatedAt == Now && task.CreatedBy == author.Id);
    }

    private async Task<TaskItem> AddTaskAsync(Guid ownerId)
    {
        var task = TaskItem.Create(ownerId, "Write report", null, null);

        await using var context = _database.CreateContext();
        context.Tasks.Add(task);
        await context.SaveChangesAsync();

        return task;
    }

    private async Task<TaskItem> ReloadTaskAsync(Guid id)
    {
        await using var context = _database.CreateContext();

        return await context.Tasks.AsNoTracking().SingleAsync(task => task.Id == id);
    }
}
