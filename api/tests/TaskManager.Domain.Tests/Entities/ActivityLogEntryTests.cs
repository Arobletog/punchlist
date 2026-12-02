using Shouldly;
using TaskManager.Domain.Common;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Domain.Tests.Entities;

public class ActivityLogEntryTests
{
    private static readonly DateTime Now = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_KeepsWhoDidWhatToWhichRecordAndWhen()
    {
        var entityId = Guid.NewGuid();
        var actorId = Guid.NewGuid();

        var entry = ActivityLogEntry.Create(
            ActivityAction.Updated, "Task", entityId, " Write report ", "title, status", actorId, "jane@example.com", Now);

        entry.Id.ShouldNotBe(Guid.Empty);
        entry.Action.ShouldBe(ActivityAction.Updated);
        entry.EntityType.ShouldBe("Task");
        entry.EntityId.ShouldBe(entityId);
        entry.Summary.ShouldBe("Write report");
        entry.Changes.ShouldBe("title, status");
        entry.ActorId.ShouldBe(actorId);
        entry.ActorName.ShouldBe("jane@example.com");
        entry.OccurredAt.ShouldBe(Now);
    }

    [Fact]
    public void Create_WithoutAnActor_IsAllowed()
    {
        var entry = ActivityLogEntry.Create(ActivityAction.Created, "User", Guid.NewGuid(), "new@example.com", null, null, null, Now);

        entry.ActorId.ShouldBeNull();
        entry.ActorName.ShouldBeNull();
        entry.Changes.ShouldBeNull();
    }

    [Fact]
    public void Create_ShortensTextThatWouldNotFit_InsteadOfFailing()
    {
        var entry = ActivityLogEntry.Create(
            ActivityAction.Created, "Task", Guid.NewGuid(), new string('t', 500), new string('c', 500), null, null, Now);

        entry.Summary.Length.ShouldBe(ActivityLogEntry.SummaryMaxLength);
        entry.Summary.ShouldEndWith("…");
        entry.Changes!.Length.ShouldBe(ActivityLogEntry.ChangesMaxLength);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_WithoutAnEntityType_Throws(string entityType)
    {
        Should.Throw<DomainException>(() =>
            ActivityLogEntry.Create(ActivityAction.Created, entityType, null, "summary", null, null, null, Now));
    }

    [Fact]
    public void Create_WithAnUndefinedAction_Throws()
    {
        Should.Throw<DomainException>(() =>
            ActivityLogEntry.Create((ActivityAction)42, "Task", null, "summary", null, null, null, Now));
    }

    [Fact]
    public void SignedIn_DescribesTheUserAsBothSubjectAndActor()
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hash");

        var entry = ActivityLogEntry.SignedIn(user, Now);

        entry.Action.ShouldBe(ActivityAction.SignedIn);
        entry.EntityType.ShouldBe("User");
        entry.EntityId.ShouldBe(user.Id);
        entry.Summary.ShouldBe("jane@example.com");
        entry.ActorId.ShouldBe(user.Id);
        entry.ActorName.ShouldBe("jane@example.com");
    }

    [Fact]
    public void Entities_SayHowTheActivityLogShouldDescribeThem()
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hash");
        var task = TaskItem.Create(user.Id, "Write report", null, null);

        (user.ActivityEntityType, user.ActivityLabel()).ShouldBe(("User", "jane@example.com"));
        (task.ActivityEntityType, task.ActivityLabel()).ShouldBe(("Task", "Write report"));
    }
}
