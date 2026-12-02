using FluentValidation;
using ValidationException = TaskManager.Application.Exceptions.ValidationException;

namespace TaskManager.Application.Common;

internal static class ValidationExtensions
{
    /// <summary>Runs the validator and throws a <see cref="ValidationException"/> when the request is invalid.</summary>
    public static async Task EnsureValidAsync<T>(
        this IValidator<T> validator,
        T request,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);

        if (!result.IsValid)
        {
            throw new ValidationException(result);
        }
    }
}
