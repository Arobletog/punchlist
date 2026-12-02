using Shouldly;
using TaskManager.Application.Features.Users;
using TaskManager.Application.Features.Users.Models;
using TaskManager.Application.Features.Users.Validators;

namespace TaskManager.Application.Tests.Features.Users;

public class PhotoUploadValidatorTests
{
    private readonly PhotoUploadValidator _sut = new();

    [Fact]
    public void Validate_WithASizeWithinTheLimit_IsValid()
    {
        _sut.Validate(new PhotoUpload(Stream.Null, PhotoRules.MaxSizeBytes)).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_WithNoContent_AsksForAnImage(long length)
    {
        var failure = _sut.Validate(new PhotoUpload(Stream.Null, length)).Errors.ShouldHaveSingleItem();

        failure.PropertyName.ShouldBe(UserErrors.PhotoField);
        failure.ErrorMessage.ShouldBe(UserErrors.PhotoEmptyMessage);
    }

    [Fact]
    public void Validate_OverTheLimit_SaysHowLargeItMayBe()
    {
        var failure = _sut.Validate(new PhotoUpload(Stream.Null, PhotoRules.MaxSizeBytes + 1)).Errors.ShouldHaveSingleItem();

        failure.PropertyName.ShouldBe(UserErrors.PhotoField);
        failure.ErrorMessage.ShouldBe(UserErrors.PhotoTooLargeMessage);
    }
}
