using TaskManager.Domain.Common;
using TaskManager.Domain.Enums;

namespace TaskManager.Domain.Entities;

public sealed class TaskItem : AuditableEntity
{
    public const int TitleMaxLength = 150;
    public const int DescriptionMaxLength = 2000;

    // Required by EF Core.
    private TaskItem()
    {
    }

    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public TaskItemStatus Status { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public Guid OwnerId { get; private set; }

    public bool IsOwnedBy(Guid userId) => OwnerId == userId;

    public override string ActivityEntityType => "Task";

    public override string ActivityLabel() => Title;

    public static TaskItem Create(Guid ownerId, string title, string? description, DateOnly? dueDate)
    {
        if (ownerId == Guid.Empty)
        {
            throw new DomainException("A task must have an owner.");
        }

        return new TaskItem
        {
            Id = Guid.NewGuid(),
            OwnerId = ownerId,
            Title = ValidateTitle(title),
            Description = ValidateDescription(description),
            Status = TaskItemStatus.Pending,
            DueDate = dueDate
        };
    }

    public void UpdateDetails(string title, string? description, DateOnly? dueDate)
    {
        Title = ValidateTitle(title);
        Description = ValidateDescription(description);
        DueDate = dueDate;
    }

    public void ChangeStatus(TaskItemStatus status)
    {
        if (!Enum.IsDefined(status))
        {
            throw new DomainException("Unknown task status.");
        }

        Status = status;
    }

    private static string ValidateTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("Title is required.");
        }

        var trimmed = title.Trim();

        if (trimmed.Length > TitleMaxLength)
        {
            throw new DomainException($"Title must not exceed {TitleMaxLength} characters.");
        }

        return trimmed;
    }

    private static string? ValidateDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var trimmed = description.Trim();

        if (trimmed.Length > DescriptionMaxLength)
        {
            throw new DomainException($"Description must not exceed {DescriptionMaxLength} characters.");
        }

        return trimmed;
    }
}
