using Shouldly;
using TaskManager.Domain.Common;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Domain.Tests.Entities;

public class TaskItemTests
{
    private static readonly Guid OwnerId = Guid.NewGuid();
    private static readonly DateOnly DueDate = new(2026, 2, 1);

    [Fact]
    public void Create_WithValidData_ReturnsPendingTaskOwnedByUser()
    {
        var task = TaskItem.Create(OwnerId, "  Write report  ", "  Quarterly numbers  ", DueDate);

        task.Id.ShouldNotBe(Guid.Empty);
        task.OwnerId.ShouldBe(OwnerId);
        task.Title.ShouldBe("Write report");
        task.Description.ShouldBe("Quarterly numbers");
        task.Status.ShouldBe(TaskItemStatus.Pending);
        task.DueDate.ShouldBe(DueDate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankDescription_StoresNull(string? description)
    {
        var task = TaskItem.Create(OwnerId, "Title", description, null);

        task.Description.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithBlankTitle_Throws(string title)
    {
        Should.Throw<DomainException>(() => TaskItem.Create(OwnerId, title, null, null));
    }

    [Fact]
    public void Create_WithTitleTooLong_Throws()
    {
        var title = new string('a', TaskItem.TitleMaxLength + 1);

        Should.Throw<DomainException>(() => TaskItem.Create(OwnerId, title, null, null));
    }

    [Fact]
    public void Create_WithDescriptionTooLong_Throws()
    {
        var description = new string('a', TaskItem.DescriptionMaxLength + 1);

        Should.Throw<DomainException>(() => TaskItem.Create(OwnerId, "Title", description, null));
    }

    [Fact]
    public void Create_WithoutOwner_Throws()
    {
        Should.Throw<DomainException>(() => TaskItem.Create(Guid.Empty, "Title", null, null));
    }

    [Fact]
    public void UpdateDetails_WithValidData_ChangesFields()
    {
        var task = TaskItem.Create(OwnerId, "Old", "Old description", null);

        task.UpdateDetails("New", null, DueDate);

        task.Title.ShouldBe("New");
        task.Description.ShouldBeNull();
        task.DueDate.ShouldBe(DueDate);
    }

    [Fact]
    public void UpdateDetails_WithBlankTitle_ThrowsAndKeepsState()
    {
        var task = TaskItem.Create(OwnerId, "Old", null, null);

        Should.Throw<DomainException>(() => task.UpdateDetails(" ", null, null));

        task.Title.ShouldBe("Old");
    }

    [Fact]
    public void ChangeStatus_ToDifferentStatus_UpdatesStatus()
    {
        var task = TaskItem.Create(OwnerId, "Title", null, null);

        task.ChangeStatus(TaskItemStatus.Completed);

        task.Status.ShouldBe(TaskItemStatus.Completed);
    }

    [Fact]
    public void NewTask_HasNoAuditStampsUntilItIsSaved()
    {
        var task = TaskItem.Create(OwnerId, "Title", null, null);

        task.CreatedAt.ShouldBe(default);
        task.CreatedBy.ShouldBeNull();
        task.ModifiedAt.ShouldBeNull();
        task.ModifiedBy.ShouldBeNull();
    }

    [Fact]
    public void ChangeStatus_ToUndefinedValue_Throws()
    {
        var task = TaskItem.Create(OwnerId, "Title", null, null);

        Should.Throw<DomainException>(() => task.ChangeStatus((TaskItemStatus)99));
    }

    [Fact]
    public void IsOwnedBy_ReturnsTrueOnlyForOwner()
    {
        var task = TaskItem.Create(OwnerId, "Title", null, null);

        task.IsOwnedBy(OwnerId).ShouldBeTrue();
        task.IsOwnedBy(Guid.NewGuid()).ShouldBeFalse();
    }
}
