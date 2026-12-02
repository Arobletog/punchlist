using TaskManager.Domain.Enums;

namespace TaskManager.Application.Features.Activity.Models;

public sealed record ActivityLogQuery(
    int Page = 1,
    int PageSize = ActivityLogQuery.DefaultPageSize,
    ActivityAction? Action = null,
    string? EntityType = null)
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
}
