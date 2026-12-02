namespace TaskManager.Infrastructure.Activity;

/// <summary>
/// Says which kinds of record the activity log follows and how to describe them. This is the only
/// place that connects the log to an application's own entities: the entities themselves, and the
/// log, know nothing about each other.
/// </summary>
public sealed class ActivityLogTracking
{
    private readonly Dictionary<Type, TrackedEntity> _tracked = [];

    /// <param name="name">What the log calls this kind of record, e.g. "Task".</param>
    /// <param name="label">What identifies one record to a person, e.g. a task's title.</param>
    /// <param name="fields">
    /// The properties worth mentioning when they change, with the name a person would use, in the
    /// order they should be listed. Properties left out (bookkeeping, tokens) are never mentioned,
    /// and an update that touches only those is not logged at all. Only names are logged, never values.
    /// </param>
    public ActivityLogTracking Track<TEntity>(
        string name,
        Func<TEntity, string> label,
        params (string Property, string Label)[] fields)
        where TEntity : class
    {
        _tracked[typeof(TEntity)] = new TrackedEntity(name, entity => label((TEntity)entity), fields);

        return this;
    }

    internal TrackedEntity? Find(Type entityType) => _tracked.GetValueOrDefault(entityType);
}

internal sealed record TrackedEntity(
    string Name,
    Func<object, string> Label,
    IReadOnlyList<(string Property, string Label)> Fields);
