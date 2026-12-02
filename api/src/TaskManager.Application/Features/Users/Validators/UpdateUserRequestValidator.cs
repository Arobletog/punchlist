using FluentValidation;
using TaskManager.Application.Features.Auth.Validators;
using TaskManager.Application.Features.Users.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Users.Validators;

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().EmailAddress().MaximumLength(User.EmailMaxLength);
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(User.FullNameMaxLength);
        RuleFor(request => request.Role).IsInEnum();

        RuleFor(request => request.Password!)
            .StrongPassword()
            .When(request => !string.IsNullOrEmpty(request.Password));
    }
}
