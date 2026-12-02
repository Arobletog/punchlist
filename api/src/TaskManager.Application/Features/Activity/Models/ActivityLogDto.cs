using TaskManager.Domain.Entities;
using TaskManager.Domain.Enums;

namespace TaskManager.Application.Features.Activity.Models;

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
