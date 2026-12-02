using FluentValidation.Results;

namespace TaskManager.Application.Exceptions;

/// <summary>One or more fields of the request are invalid. 400, with the messages grouped by field.</summary>
public sealed class ValidationException : AppException
{
    public const string ErrorCode = "validation_failed";

    public ValidationException(ValidationResult result)
        : this(result.Errors
            .GroupBy(failure => failure.PropertyName)
            .ToDictionary(
                group => group.Key,
                group => group.Select(failure => failure.ErrorMessage).Distinct().ToArray()))
    {
    }

    public ValidationException(string field, string message)
        : this(new Dictionary<string, string[]> { [field] = [message] })
    {
    }

    private ValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base(ErrorCode, "One or more validation errors occurred.")
    {
        Errors = errors;
    }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}
