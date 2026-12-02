using FluentValidation;
using TaskManager.Application.Features.Tasks.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Tasks.Validators;

public sealed class UpdateTaskRequestValidator : AbstractValidator<UpdateTaskRequest>
{
    public UpdateTaskRequestValidator()
    {
        RuleFor(request => request.Title)
            .NotEmpty()
            .MaximumLength(TaskItem.TitleMaxLength);

        RuleFor(request => request.Description)
            .MaximumLength(TaskItem.DescriptionMaxLength);

        RuleFor(request => request.Status)
            .IsInEnum();
    }
}
