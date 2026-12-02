using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Features.Activity;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Infrastructure.Activity;

/// <summary>
/// Turns the pending changes of a save into activity log entries, so every create, update and
/// delete of a tracked record is logged without any use case having to remember it. The entries
/// are saved in the same transaction as the changes they describe: there is never one without the other.
/// </summary>
public sealed class ActivityRecorder(ActivityLogTracking options)
{
    public List<ActivityLogEntry> Describe(
        ChangeTracker changeTracker,
        DateTime now,
        ICurrentUser currentUser,
        IRequestContext requestContext)
    {
        var entries = new List<ActivityLogEntry>();
        ActivityClient? client = null;

        foreach (var entry in changeTracker.Entries())
        {
            if (options.Find(entry.Metadata.ClrType) is not { } tracked || ActionFor(entry.State) is not { } action)
            {
                continue;
            }

            var changes = action == ActivityAction.Updated ? DescribeChanges(entry, tracked) : null;

            // An update that only touched fields nobody asked to follow (a re-issued token, say) is not news.
            if (action == ActivityAction.Updated && changes is null)
            {
                continue;
            }

            entries.Add(ActivityLogEntry.Create(
                action,
                tracked.Name,
                KeyOf(entry),
                tracked.Label(entry.Entity),
                changes,
                currentUser.UserIdOrNull,
                currentUser.Email,
                now,
                client ??= ActivityClients.Describe(requestContext.Client)));
        }

        return entries;
    }

    private static ActivityAction? ActionFor(EntityState state) => state switch
    {
        EntityState.Added => ActivityAction.Created,
        EntityState.Modified => ActivityAction.Updated,
        EntityState.Deleted => ActivityAction.Deleted,
        _ => null
    };

    private static string? DescribeChanges(EntityEntry entry, TrackedEntity tracked)
    {
        var modified = entry.Properties
            .Where(property => property.IsModified)
            .Select(property => property.Metadata.Name)
            .ToHashSet();

        var labels = tracked.Fields
            .Where(field => modified.Contains(field.Property))
            .Select(field => field.Label)
            .ToList();

        return labels.Count == 0 ? null : string.Join(", ", labels);
    }

    /// <summary>The record's id, when it has a single Guid key; other keys are simply not recorded.</summary>
    private static Guid? KeyOf(EntityEntry entry) =>
        entry.Metadata.FindPrimaryKey()?.Properties is [var key] ? entry.Property(key.Name).CurrentValue as Guid? : null;
}
