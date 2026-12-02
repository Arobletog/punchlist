using FluentValidation;
using TaskManager.Application.Features.Users.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Users.Validators;

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(User.FullNameMaxLength);
    }
}
