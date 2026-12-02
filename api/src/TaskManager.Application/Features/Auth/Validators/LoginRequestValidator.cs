using FluentValidation;
using TaskManager.Application.Features.Auth.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Auth.Validators;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().MaximumLength(User.EmailMaxLength);
        RuleFor(request => request.Password).NotEmpty();
    }
}
