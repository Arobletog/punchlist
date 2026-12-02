using FluentValidation;
using TaskManager.Application.Features.Users.Models;

namespace TaskManager.Application.Features.Users.Validators;

/// <summary>
/// Checks what can be known before reading the file. The image format is checked afterwards from the
/// content itself, in <see cref="UserPhotoService"/>.
/// </summary>
public sealed class PhotoUploadValidator : AbstractValidator<PhotoUpload>
{
    public PhotoUploadValidator()
    {
        RuleFor(upload => upload.Length)
            .Cascade(CascadeMode.Stop)
            .GreaterThan(0).WithMessage(UserErrors.PhotoEmptyMessage)
            .LessThanOrEqualTo(PhotoRules.MaxSizeBytes).WithMessage(UserErrors.PhotoTooLargeMessage)
            .OverridePropertyName(UserErrors.PhotoField);
    }
}
