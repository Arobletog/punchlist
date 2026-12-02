using Shouldly;
using TaskManager.Domain.Entities;

namespace TaskManager.Domain.Tests.Common;

public class AuditableEntityTests
{
    private static readonly DateTime Now = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Author = Guid.NewGuid();

    [Fact]
    public void MarkCreated_RecordsWhoAndWhen_AndLeavesModificationEmpty()
    {
        var task = TaskItem.Create(Guid.NewGuid(), "Title", null, null);

        task.MarkCreated(Now, Author);

        task.CreatedAt.ShouldBe(Now);
        task.CreatedBy.ShouldBe(Author);
        task.ModifiedAt.ShouldBeNull();
        task.ModifiedBy.ShouldBeNull();
    }

    [Fact]
    public void MarkModified_RecordsWhoAndWhen_AndKeepsTheCreationStamps()
    {
        var editor = Guid.NewGuid();
        var task = TaskItem.Create(Guid.NewGuid(), "Title", null, null);
        task.MarkCreated(Now, Author);

        task.MarkModified(Now.AddHours(2), editor);

        task.ModifiedAt.ShouldBe(Now.AddHours(2));
        task.ModifiedBy.ShouldBe(editor);
        task.CreatedAt.ShouldBe(Now);
        task.CreatedBy.ShouldBe(Author);
    }

    [Fact]
    public void Stamps_AcceptAnAnonymousAuthor()
    {
        var user = User.Create("jane@example.com", "Jane Doe", "hash");

        user.MarkCreated(Now, by: null);

        user.CreatedAt.ShouldBe(Now);
        user.CreatedBy.ShouldBeNull();
    }
}
