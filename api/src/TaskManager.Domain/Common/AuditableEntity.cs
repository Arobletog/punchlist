namespace TaskManager.Domain.Common;

/// <summary>
/// Who created and last modified a record, and when. Entities never set these themselves: the
/// persistence layer stamps them in one place when changes are saved, so no use case can forget to.
/// </summary>
public abstract class AuditableEntity
{
    public DateTime CreatedAt { get; private set; }

    /// <summary>Id of the user who created the record; null when nobody was signed in (registration, seeding).</summary>
    public Guid? CreatedBy { get; private set; }

    /// <summary>Null until the record is changed for the first time.</summary>
    public DateTime? ModifiedAt { get; private set; }

    public Guid? ModifiedBy { get; private set; }

    /// <summary>What the activity log calls this kind of record, e.g. "Task".</summary>
    public abstract string ActivityEntityType { get; }

    /// <summary>What identifies this record to a person reading the activity log, e.g. a task's title.</summary>
    public abstract string ActivityLabel();

    public void MarkCreated(DateTime atUtc, Guid? by)
    {
        CreatedAt = atUtc;
        CreatedBy = by;
    }

    public void MarkModified(DateTime atUtc, Guid? by)
    {
        ModifiedAt = atUtc;
        ModifiedBy = by;
    }
}
