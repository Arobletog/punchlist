using TaskManager.Domain.Common;
using TaskManager.Domain.Enums;

namespace TaskManager.Domain.Entities;

/// <summary>
/// One line of the activity log: who did what to which record, and when. Entries are written once
/// and never changed. They describe a record by name and list which fields changed, but never hold
/// the values themselves, so the log cannot leak a password hash or someone's task contents.
/// </summary>
public sealed class ActivityLogEntry
{
    public const int EntityTypeMaxLength = 50;
    public const int SummaryMaxLength = 200;
    public const int ChangesMaxLength = 300;
    public const int ActorNameMaxLength = 256;

    // Required by EF Core.
    private ActivityLogEntry()
    {
    }

    public Guid Id { get; private set; }
    public DateTime OccurredAt { get; private set; }
    public ActivityAction Action { get; private set; }

    /// <summary>Kind of record the action was about, e.g. "Task" or "User".</summary>
    public string EntityType { get; private set; } = string.Empty;

    public Guid? EntityId { get; private set; }

    /// <summary>What identifies the record to a person: a task's title, a user's email.</summary>
    public string Summary { get; private set; } = string.Empty;

    /// <summary>For updates: the fields that changed, e.g. "title, status". Null otherwise.</summary>
    public string? Changes { get; private set; }

    /// <summary>Who did it; null when nobody was signed in (registration, seeding).</summary>
    public Guid? ActorId { get; private set; }

    /// <summary>The actor's email at the time, kept so the entry still reads well after the user is deleted.</summary>
    public string? ActorName { get; private set; }

    public static ActivityLogEntry Create(
        ActivityAction action,
        string entityType,
        Guid? entityId,
        string summary,
        string? changes,
        Guid? actorId,
        string? actorName,
        DateTime occurredAtUtc)
    {
        if (!Enum.IsDefined(action))
        {
            throw new DomainException("Unknown activity action.");
        }

        if (string.IsNullOrWhiteSpace(entityType))
        {
            throw new DomainException("The activity must say what kind of record it is about.");
        }

        return new ActivityLogEntry
        {
            Id = Guid.NewGuid(),
            Action = action,
            EntityType = Truncate(entityType.Trim(), EntityTypeMaxLength),
            EntityId = entityId,
            Summary = Truncate(summary.Trim(), SummaryMaxLength),
            Changes = string.IsNullOrWhiteSpace(changes) ? null : Truncate(changes.Trim(), ChangesMaxLength),
            ActorId = actorId,
            ActorName = string.IsNullOrWhiteSpace(actorName) ? null : Truncate(actorName.Trim(), ActorNameMaxLength),
            OccurredAt = occurredAtUtc
        };
    }

    /// <summary>A sign-in changes no record, so it is logged explicitly; the user is their own actor.</summary>
    public static ActivityLogEntry SignedIn(User user, DateTime occurredAtUtc) =>
        Create(ActivityAction.SignedIn, user.ActivityEntityType, user.Id, user.ActivityLabel(), null, user.Id, user.Email, occurredAtUtc);

    // A log entry must never fail to be written because a title happened to be long.
    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…";
}
