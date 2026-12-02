using FluentValidation;
using TaskManager.Application.Features.Auth.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Auth.Validators;

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(request => request.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(User.EmailMaxLength);

        RuleFor(request => request.FullName)
            .NotEmpty()
            .MaximumLength(User.FullNameMaxLength);

        RuleFor(request => request.Password).StrongPassword();
    }
}
