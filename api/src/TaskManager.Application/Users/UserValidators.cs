using FluentValidation;
using TaskManager.Application.Auth;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Users;

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(User.FullNameMaxLength);
    }
}

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(request => request.Email).NotEmpty().EmailAddress().MaximumLength(User.EmailMaxLength);
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(User.FullNameMaxLength);
        RuleFor(request => request.Password).StrongPassword();
        RuleFor(request => request.Role).IsInEnum();
    }
}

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
