using Microsoft.EntityFrameworkCore;
using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Activity;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;
using TaskManager.Infrastructure.Activity;
using TaskManager.Infrastructure.Persistence;
using TaskManager.Infrastructure.Persistence.Repositories;

namespace TaskManager.Infrastructure.Tests.Persistence;

/// <summary>
/// The activity log is written by <see cref="AppDbContext"/> as part of every save, so these tests
/// drive it the way the application does: change entities, save, read the log.
/// </summary>
public sealed class ActivityRecordingTests : IDisposable
{
    private static readonly DateTime Now = SqliteDatabase.Now;

    private readonly SqliteDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task CreatingARecord_IsLoggedWithItsNameAndTheSignedInUser()
    {
        var author = await SignInNewUserAsync();

        var task = await AddTaskAsync(author.Id, "Write report");

        var entry = (await LogAsync(ActivityAction.Created, "Task")).ShouldHaveSingleItem();
        entry.EntityId.ShouldBe(task.Id);
        entry.Summary.ShouldBe("Write report");
        entry.Changes.ShouldBeNull();
        entry.ActorId.ShouldBe(author.Id);
        entry.ActorName.ShouldBe(author.Email);
        entry.OccurredAt.ShouldBe(Now);
    }

    [Fact]
    public async Task UpdatingARecord_IsLoggedWithTheNamesOfTheFieldsThatChanged()
    {
        var author = await SignInNewUserAsync();
        var task = await AddTaskAsync(author.Id, "Write report");

        await using (var context = _database.CreateContext())
        {
            var tracked = await context.Tasks.SingleAsync(saved => saved.Id == task.Id, TestContext.Current.CancellationToken);
            tracked.UpdateDetails("Write final report", null, null);
            tracked.ChangeStatus(TaskItemStatus.Completed);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var entry = (await LogAsync(ActivityAction.Updated, "Task")).ShouldHaveSingleItem();
        entry.Summary.ShouldBe("Write final report");
        entry.Changes.ShouldBe("title, status");
    }

    [Fact]
    public async Task UpdatingARecord_NeverLogsTheValues_OnlyThatTheyChanged()
    {
        var admin = await SignInNewUserAsync();

        await using (var context = _database.CreateContext())
        {
            var tracked = await context.Users.SingleAsync(user => user.Id == admin.Id, TestContext.Current.CancellationToken);
            tracked.ChangePassword("new-secret-hash");
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var entry = (await LogAsync(ActivityAction.Updated, "User")).ShouldHaveSingleItem();
        entry.Changes.ShouldBe("password");
        entry.Summary.ShouldNotContain("new-secret-hash");
    }

    [Fact]
    public async Task SavingWithoutRealChanges_LogsNothing()
    {
        var author = await SignInNewUserAsync();
        var task = await AddTaskAsync(author.Id, "Write report");

        await using (var context = _database.CreateContext())
        {
            var tracked = await context.Tasks.SingleAsync(saved => saved.Id == task.Id, TestContext.Current.CancellationToken);
            tracked.ChangeStatus(tracked.Status);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await LogAsync(ActivityAction.Updated)).ShouldBeEmpty();
    }

    [Fact]
    public async Task ChangesToBookkeepingFieldsOnly_AreNotLogged()
    {
        var user = await _database.AddUserAsync();

        await using (var context = _database.CreateContext())
        {
            var tracked = await context.Users.SingleAsync(saved => saved.Id == user.Id, TestContext.Current.CancellationToken);
            tracked.IssueEmailConfirmationToken("token-hash", Now.AddHours(24));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await LogAsync(ActivityAction.Updated)).ShouldBeEmpty();
    }

    [Fact]
    public async Task ConfirmingAnEmail_IsLoggedAsAChangeToTheEmailConfirmation()
    {
        var user = await _database.AddUserAsync();

        await using (var context = _database.CreateContext())
        {
            var tracked = await context.Users.SingleAsync(saved => saved.Id == user.Id, TestContext.Current.CancellationToken);
            tracked.MarkEmailConfirmed(Now);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await LogAsync(ActivityAction.Updated)).ShouldHaveSingleItem().Changes.ShouldBe("email confirmation");
    }

    [Fact]
    public async Task DeletingARecord_IsLogged_AndTheEntryOutlivesTheRecord()
    {
        var admin = await SignInNewUserAsync("admin@example.com");
        var victim = await _database.AddUserAsync("victim@example.com");

        await using (var context = _database.CreateContext())
        {
            context.Users.Remove(await context.Users.SingleAsync(user => user.Id == victim.Id, TestContext.Current.CancellationToken));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var entry = (await LogAsync(ActivityAction.Deleted, "User")).ShouldHaveSingleItem();
        entry.EntityId.ShouldBe(victim.Id);
        entry.Summary.ShouldBe("victim@example.com");
        entry.ActorId.ShouldBe(admin.Id);
    }

    [Fact]
    public async Task ChangesMadeWithoutASignedInUser_AreLoggedWithoutAnActor()
    {
        await _database.AddUserAsync("self-registered@example.com");

        var entry = (await LogAsync(ActivityAction.Created, "User")).ShouldHaveSingleItem();
        entry.Summary.ShouldBe("self-registered@example.com");
        entry.ActorId.ShouldBeNull();
        entry.ActorName.ShouldBeNull();
    }

    [Fact]
    public async Task WritingALogEntry_DoesNotLogItself()
    {
        var user = await _database.AddUserAsync();

        await using (var context = _database.CreateContext())
        {
            new ActivityLogRepository(context).Add(ActivityLogEntry.SignedIn(user.Id, user.Email, Now));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var all = await LogAsync();
        all.Select(entry => entry.Action).ShouldBe([ActivityAction.Created, ActivityAction.SignedIn], ignoreOrder: true);
    }

    [Fact]
    public async Task EveryEntry_RecordsWhereTheRequestCameFrom()
    {
        var author = await SignInNewUserAsync();
        _database.RequestContext.Client = new ClientInfo(
            "203.0.113.7",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
            "CR");

        await AddTaskAsync(author.Id, "Write report");

        var entry = (await LogAsync(ActivityAction.Created, "Task")).ShouldHaveSingleItem();
        entry.IpAddress.ShouldBe("203.0.113.7");
        entry.Browser.ShouldBe("Chrome 131");
        entry.OperatingSystem.ShouldBe("Windows 10/11");
        entry.DeviceType.ShouldBe("Desktop");
        entry.CountryCode.ShouldBe("CR");
        entry.UserAgent.ShouldStartWith("Mozilla/5.0");
    }

    [Fact]
    public async Task ChangesMadeOutsideARequest_HaveNoClientDetails()
    {
        await _database.AddUserAsync();

        var entry = (await LogAsync(ActivityAction.Created, "User")).ShouldHaveSingleItem();
        entry.IpAddress.ShouldBeNull();
        entry.Browser.ShouldBeNull();
        entry.DeviceType.ShouldBeNull();
    }

    [Fact]
    public async Task OnlyRegisteredRecords_AreLogged_WithTheNamesGivenAtRegistration()
    {
        // The log is not tied to this application's entities: what it follows is configuration.
        _database.Recorder = new ActivityRecorder(new ActivityLogTracking()
            .Track<TaskItem>("Job", task => $"#{task.Title}", (nameof(TaskItem.Status), "state")));
        var author = await _database.AddUserAsync();
        var task = await AddTaskAsync(author.Id, "Write report");

        await using (var context = _database.CreateContext())
        {
            var tracked = await context.Tasks.SingleAsync(saved => saved.Id == task.Id, TestContext.Current.CancellationToken);
            tracked.UpdateDetails("Renamed", null, null);
            tracked.ChangeStatus(TaskItemStatus.Completed);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var log = await LogAsync();
        log.ShouldAllBe(entry => entry.EntityType == "Job");
        log.Select(entry => entry.Action).ShouldBe([ActivityAction.Updated, ActivityAction.Created], ignoreOrder: true);
        log.Single(entry => entry.Action == ActivityAction.Updated).Changes.ShouldBe("state");
        log.Single(entry => entry.Action == ActivityAction.Created).Summary.ShouldBe("#Write report");
    }

    [Fact]
    public async Task List_ReturnsNewestFirst_OnePageAtATime_WithTheTotal()
    {
        var author = await SignInNewUserAsync();

        foreach (var title in new[] { "First", "Second", "Third" })
        {
            _database.Clock.Advance(TimeSpan.FromMinutes(1));
            await AddTaskAsync(author.Id, title);
        }

        await using var context = _database.CreateContext();
        var repository = new ActivityLogRepository(context);
        var filter = new ActivityLogFilter(null, "Task", Page: 1, PageSize: 2);

        var firstPage = await repository.ListAsync(filter, TestContext.Current.CancellationToken);
        var secondPage = await repository.ListAsync(filter with { Page = 2 }, TestContext.Current.CancellationToken);

        firstPage.TotalCount.ShouldBe(3);
        firstPage.Items.Select(entry => entry.Summary).ShouldBe(["Third", "Second"]);
        secondPage.Items.Select(entry => entry.Summary).ShouldBe(["First"]);
    }

    [Fact]
    public async Task List_FiltersByActionAndByEntityType()
    {
        var author = await SignInNewUserAsync();
        await AddTaskAsync(author.Id, "Write report");

        (await LogAsync(entityType: "Task")).ShouldHaveSingleItem().Summary.ShouldBe("Write report");
        (await LogAsync(entityType: "User")).ShouldHaveSingleItem().Summary.ShouldBe(author.Email);
        (await LogAsync(ActivityAction.Created)).Count.ShouldBe(2);
        (await LogAsync(ActivityAction.Deleted)).ShouldBeEmpty();
    }

    private async Task<User> SignInNewUserAsync(string email = "jane@example.com")
    {
        var user = await _database.AddUserAsync(email);
        _database.CurrentUser.UserIdOrNull = user.Id;
        _database.CurrentUser.Email = user.Email;
        return user;
    }

    private async Task<TaskItem> AddTaskAsync(Guid ownerId, string title)
    {
        var task = TaskItem.Create(ownerId, title, null, null);

        await using var context = _database.CreateContext();
        context.Tasks.Add(task);
        await context.SaveChangesAsync();

        return task;
    }

    private async Task<IReadOnlyList<ActivityLogEntry>> LogAsync(ActivityAction? action = null, string? entityType = null)
    {
        await using var context = _database.CreateContext();
        var page = await new ActivityLogRepository(context)
            .ListAsync(new ActivityLogFilter(action, entityType, 1, 100), TestContext.Current.CancellationToken);

        return page.Items;
    }
}
