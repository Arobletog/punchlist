using TaskManager.Domain.Entities;

namespace TaskManager.Application.Abstractions;

public sealed record ActivityLogPage(IReadOnlyList<ActivityLogEntry> Items, int TotalCount);
