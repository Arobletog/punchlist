using FluentValidation;

namespace TaskManager.Application.Common;

internal static class ValidationExtensions
{
    /// <summary>
    /// Runs the validator and returns a validation <see cref="Error"/>, or null when the request is valid.
    /// </summary>
    public static async Task<Error?> ValidateRequestAsync<T>(
        this IValidator<T> validator,
        T request,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);

        if (result.IsValid)
        {
            return null;
        }

        var errors = result.Errors
            .GroupBy(failure => failure.PropertyName)
            .ToDictionary(
                group => group.Key,
                group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray());

        return Error.Validation(errors);
    }
}
