using FluentValidation;

namespace TaskManager.Application.Features.Auth.Validators;

public static class PasswordRules
{
    public const int MinLength = 8;
    public const int MaxLength = 100;

    /// <summary>The password policy, shared by every request that sets a password.</summary>
    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty()
        .MinimumLength(MinLength)
        .MaximumLength(MaxLength)
        .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
        .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
        .Matches("[0-9]").WithMessage("Password must contain at least one digit.");
}
