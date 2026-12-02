namespace TaskManager.Infrastructure.Activity;

internal sealed record TrackedEntity(
    string Name,
    Func<object, string> Label,
    IReadOnlyList<(string Property, string Label)> Fields);
