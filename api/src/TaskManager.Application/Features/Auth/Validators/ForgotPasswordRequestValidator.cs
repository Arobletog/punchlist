using FluentValidation;
using TaskManager.Application.Features.Auth.Models;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Features.Auth.Validators;

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().MaximumLength(User.EmailMaxLength);
    }
}
