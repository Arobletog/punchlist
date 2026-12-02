using FluentValidation;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Common;
using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Activity;

public sealed record ActivityLogQuery(
    int Page = 1,
    int PageSize = ActivityLogQuery.DefaultPageSize,
    ActivityAction? Action = null,
    string? EntityType = null)
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
}

public sealed record ActivityLogDto(
    Guid Id,
    DateTime OccurredAt,
    ActivityAction Action,
    string EntityType,
    Guid? EntityId,
    string Summary,
    string? Changes,
    Guid? ActorId,
    string? ActorName,
    string? IpAddress,
    string? Browser,
    string? OperatingSystem,
    string? DeviceType,
    string? CountryCode,
    string? UserAgent)
{
    public static ActivityLogDto FromEntity(ActivityLogEntry entry) => new(
        entry.Id,
        entry.OccurredAt,
        entry.Action,
        entry.EntityType,
        entry.EntityId,
        entry.Summary,
        entry.Changes,
        entry.ActorId,
        entry.ActorName,
        entry.IpAddress,
        entry.Browser,
        entry.OperatingSystem,
        entry.DeviceType,
        entry.CountryCode,
        entry.UserAgent);
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public sealed class ActivityLogQueryValidator : AbstractValidator<ActivityLogQuery>
{
    public ActivityLogQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, ActivityLogQuery.MaxPageSize);
        RuleFor(query => query.Action).IsInEnum();
        RuleFor(query => query.EntityType).MaximumLength(ActivityLogEntry.EntityTypeMaxLength);
    }
}

/// <summary>Reading the activity log. Administrators only: it shows what every user did.</summary>
public interface IActivityLogService
{
    Task<Result<PagedResult<ActivityLogDto>>> ListAsync(ActivityLogQuery query, CancellationToken cancellationToken);
}

public sealed class ActivityLogService(
    IActivityLogRepository activityLog,
    ICurrentUser currentUser,
    IValidator<ActivityLogQuery> validator) : IActivityLogService
{
    public async Task<Result<PagedResult<ActivityLogDto>>> ListAsync(
        ActivityLogQuery query,
        CancellationToken cancellationToken)
    {
        if (!currentUser.IsAdmin)
        {
            return ActivityLogErrors.AdminRequired;
        }

        if (await validator.ValidateRequestAsync(query, cancellationToken) is { } validationError)
        {
            return validationError;
        }

        var entityType = string.IsNullOrWhiteSpace(query.EntityType) ? null : query.EntityType.Trim();
        var filter = new ActivityLogFilter(query.Action, entityType, query.Page, query.PageSize);
        var page = await activityLog.ListAsync(filter, cancellationToken);

        return new PagedResult<ActivityLogDto>(
            page.Items.Select(ActivityLogDto.FromEntity).ToList(),
            query.Page,
            query.PageSize,
            page.TotalCount);
    }
}

public static class ActivityLogErrors
{
    public static readonly Error AdminRequired =
        Error.Forbidden("activity.admin_required", "Only administrators can read the activity log.");
}
