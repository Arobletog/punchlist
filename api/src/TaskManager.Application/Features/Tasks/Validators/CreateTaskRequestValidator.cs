using FluentValidation;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Features.Tasks.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Tasks.Validators;

public sealed class CreateTaskRequestValidator : AbstractValidator<CreateTaskRequest>
{
    public CreateTaskRequestValidator(IDateTimeProvider clock)
    {
        RuleFor(request => request.Title)
            .NotEmpty()
            .MaximumLength(TaskItem.TitleMaxLength);

        RuleFor(request => request.Description)
            .MaximumLength(TaskItem.DescriptionMaxLength);

        // Only enforced on creation: an existing task may legitimately be overdue while it is edited.
        // The server works in UTC and does not know the caller's time zone, so "today" for a user west
        // of UTC can still be "yesterday" here. One day of tolerance avoids rejecting their valid input.
        RuleFor(request => request.DueDate)
            .Must(dueDate => dueDate >= clock.Today.AddDays(-1))
            .When(request => request.DueDate.HasValue)
            .WithMessage("Due date cannot be in the past.");
    }
}
