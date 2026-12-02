using TaskManager.Domain.Enums;

namespace TaskManager.Application.Abstractions;

/// <summary>What to show from the activity log. Null filters match everything.</summary>
public sealed record ActivityLogFilter(ActivityAction? Action, string? EntityType, int Page, int PageSize);
