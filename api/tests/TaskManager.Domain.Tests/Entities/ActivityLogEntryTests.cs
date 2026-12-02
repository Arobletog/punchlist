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

        var entry = ActivityLogEntry.SignedIn(user.Id, user.Email, Now);

        entry.Action.ShouldBe(ActivityAction.SignedIn);
        entry.EntityType.ShouldBe("User");
        entry.EntityId.ShouldBe(user.Id);
        entry.Summary.ShouldBe("jane@example.com");
        entry.ActorId.ShouldBe(user.Id);
        entry.ActorName.ShouldBe("jane@example.com");
    }

    [Fact]
    public void Create_KeepsWhereTheActionCameFrom()
    {
        var client = new ActivityClient("203.0.113.7", "Mozilla/5.0 ...", "Chrome 131", "Windows 10/11", "Desktop", "cr");

        var entry = ActivityLogEntry.Create(
            ActivityAction.Created, "Task", Guid.NewGuid(), "Write report", null, null, null, Now, client);

        entry.IpAddress.ShouldBe("203.0.113.7");
        entry.UserAgent.ShouldBe("Mozilla/5.0 ...");
        entry.Browser.ShouldBe("Chrome 131");
        entry.OperatingSystem.ShouldBe("Windows 10/11");
        entry.DeviceType.ShouldBe("Desktop");
        entry.CountryCode.ShouldBe("CR");
    }

    [Fact]
    public void Create_WithoutClientDetails_LeavesThemEmpty()
    {
        var entry = ActivityLogEntry.Create(ActivityAction.Created, "Task", null, "Seeded", null, null, null, Now);

        entry.IpAddress.ShouldBeNull();
        entry.Browser.ShouldBeNull();
        entry.CountryCode.ShouldBeNull();
    }

    [Theory]
    [InlineData("USA")]
    [InlineData("1A")]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_IgnoresACountryThatIsNotATwoLetterCode(string country)
    {
        var client = ActivityClient.Unknown with { CountryCode = country };

        var entry = ActivityLogEntry.Create(ActivityAction.Created, "Task", null, "x", null, null, null, Now, client);

        entry.CountryCode.ShouldBeNull();
    }

    [Fact]
    public void Create_ShortensAnOverlongUserAgent_InsteadOfFailing()
    {
        var client = ActivityClient.Unknown with { UserAgent = new string('u', 2000) };

        var entry = ActivityLogEntry.Create(ActivityAction.Created, "Task", null, "x", null, null, null, Now, client);

        entry.UserAgent!.Length.ShouldBe(ActivityLogEntry.UserAgentMaxLength);
    }

    [Fact]
    public void SignedIn_KeepsTheClientDetails()
    {
        var client = ActivityClient.Unknown with { IpAddress = "203.0.113.7", CountryCode = "US" };

        var entry = ActivityLogEntry.SignedIn(Guid.NewGuid(), "jane@example.com", Now, client);

        entry.IpAddress.ShouldBe("203.0.113.7");
        entry.CountryCode.ShouldBe("US");
    }
}
