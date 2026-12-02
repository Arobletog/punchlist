using FluentValidation;
using TaskManager.Application.Features.Activity.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Activity.Validators;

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
