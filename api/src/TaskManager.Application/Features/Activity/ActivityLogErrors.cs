using TaskManager.Application.Exceptions;

namespace TaskManager.Application.Features.Activity;

/// <summary>The failures the activity log can end in, each with its stable code.</summary>
public static class ActivityLogErrors
{
    public static ForbiddenException AdminRequired() =>
        new("activity.admin_required", "Only administrators can read the activity log.");
}
