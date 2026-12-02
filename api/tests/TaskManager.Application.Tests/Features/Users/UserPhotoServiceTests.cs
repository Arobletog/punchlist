using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Exceptions;
using TaskManager.Application.Features.Users;
using TaskManager.Application.Features.Users.Models;
using TaskManager.Application.Features.Users.Validators;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Tests.Features.Users;

public class UserPhotoServiceTests
{
    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private static readonly byte[] JpegHeader = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFileStorage _fileStorage = Substitute.For<IFileStorage>();
    private readonly User _user = User.Create("jane@example.com", "Jane Doe", "hashed");
    private readonly UserPhotoService _sut;

    public UserPhotoServiceTests()
    {
        _currentUser.UserId.Returns(_user.Id);
        _users.GetByIdAsync(_user.Id, Arg.Any<CancellationToken>()).Returns(_user);

        _sut = new UserPhotoService(
            _users,
            _unitOfWork,
            _currentUser,
            _fileStorage,
            new PhotoUploadValidator(),
            NullLogger<UserPhotoService>.Instance);
    }

    [Fact]
    public async Task UploadAsync_WithAPng_StoresItUnderANewKeyAndRemembersTheKey()
    {
        var result = await _sut.UploadAsync(_user.Id, Upload(PngHeader), TestContext.Current.CancellationToken);

        _user.PhotoKey.ShouldNotBeNull();
        _user.PhotoKey.ShouldStartWith($"users/{_user.Id:N}/");
        _user.PhotoKey.ShouldEndWith(".png");
        result.PhotoVersion.ShouldBe(PhotoKeys.VersionOf(_user.PhotoKey));
        await _fileStorage.Received(1).UploadAsync(
            _user.PhotoKey, Arg.Any<Stream>(), "image/png", Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadAsync_SendsTheWholeFileToTheStorage()
    {
        byte[]? stored = null;
        await _fileStorage.UploadAsync(
            Arg.Any<string>(),
            Arg.Do<Stream>(stream => stored = ReadAll(stream)),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());

        await _sut.UploadAsync(_user.Id, Upload(JpegHeader), TestContext.Current.CancellationToken);

        stored.ShouldBe(JpegHeader);
    }

    [Fact]
    public async Task UploadAsync_DerivesTheContentTypeFromTheBytes_NotFromTheClient()
    {
        await _sut.UploadAsync(_user.Id, Upload(JpegHeader), TestContext.Current.CancellationToken);

        _user.PhotoKey!.ShouldEndWith(".jpg");
        await _fileStorage.Received(1).UploadAsync(
            Arg.Any<string>(), Arg.Any<Stream>(), "image/jpeg", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadAsync_WhenReplacingAPhoto_DeletesTheOldFileAfterSaving()
    {
        _user.SetPhoto("users/jane/old.jpg");

        await _sut.UploadAsync(_user.Id, Upload(PngHeader), TestContext.Current.CancellationToken);

        _user.PhotoKey.ShouldNotBe("users/jane/old.jpg");
        Received.InOrder(() =>
        {
            _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>());
            _fileStorage.DeleteAsync("users/jane/old.jpg", Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task UploadAsync_WhenTheOldFileCannotBeDeleted_StillSucceeds()
    {
        _user.SetPhoto("users/jane/old.jpg");
        _fileStorage.DeleteAsync("users/jane/old.jpg", Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("storage hiccup"));

        await Should.NotThrowAsync(() => _sut.UploadAsync(_user.Id, Upload(PngHeader), TestContext.Current.CancellationToken));

        _user.PhotoKey.ShouldNotBe("users/jane/old.jpg");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadAsync_WithAFileThatIsNotAnImage_IsRejectedBeforeReachingTheStorage()
    {
        var script = "<script>alert(1)</script>"u8.ToArray();

        var exception = await Should.ThrowAsync<ValidationException>(
            () => _sut.UploadAsync(_user.Id, Upload(script), TestContext.Current.CancellationToken));

        exception.Errors[UserErrors.PhotoField].ShouldBe([UserErrors.PhotoFormatMessage]);
        _user.PhotoKey.ShouldBeNull();
        await _fileStorage.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UploadAsync_WithAnEmptyFile_IsRejected()
    {
        var exception = await Should.ThrowAsync<ValidationException>(
            () => _sut.UploadAsync(_user.Id, Upload([]), TestContext.Current.CancellationToken));

        exception.Errors[UserErrors.PhotoField].ShouldBe([UserErrors.PhotoEmptyMessage]);
    }

    [Fact]
    public async Task UploadAsync_WithADeclaredSizeOverTheLimit_IsRejectedWithoutReadingTheContent()
    {
        var content = Substitute.For<Stream>();

        var exception = await Should.ThrowAsync<ValidationException>(() => _sut.UploadAsync(
            _user.Id, new PhotoUpload(content, PhotoRules.MaxSizeBytes + 1), TestContext.Current.CancellationToken));

        exception.Errors[UserErrors.PhotoField].ShouldBe([UserErrors.PhotoTooLargeMessage]);
        content.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task UploadAsync_WhenTheContentIsLargerThanItsDeclaredSize_IsRejected()
    {
        var oversized = new byte[PhotoRules.MaxSizeBytes + 10];
        PngHeader.CopyTo(oversized, 0);

        var exception = await Should.ThrowAsync<ValidationException>(() => _sut.UploadAsync(
            _user.Id, new PhotoUpload(new MemoryStream(oversized), Length: 100), TestContext.Current.CancellationToken));

        exception.Errors[UserErrors.PhotoField].ShouldBe([UserErrors.PhotoTooLargeMessage]);
        await _fileStorage.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UploadAsync_ForAnotherUser_IsForbiddenForRegularUsers()
    {
        var exception = await Should.ThrowAsync<ForbiddenException>(
            () => _sut.UploadAsync(Guid.NewGuid(), Upload(PngHeader), TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.NotAllowed().Code);
        await _fileStorage.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UploadAsync_ForAnotherUser_IsAllowedForAdministrators()
    {
        var other = User.Create("john@example.com", "John Roe", "hashed");
        _users.GetByIdAsync(other.Id, Arg.Any<CancellationToken>()).Returns(other);
        _currentUser.IsAdmin.Returns(true);

        await _sut.UploadAsync(other.Id, Upload(PngHeader), TestContext.Current.CancellationToken);

        other.PhotoKey.ShouldNotBeNull();
    }

    [Fact]
    public async Task UploadAsync_WhenUserDoesNotExist_ThrowsNotFound()
    {
        _currentUser.IsAdmin.Returns(true);

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => _sut.UploadAsync(Guid.NewGuid(), Upload(PngHeader), TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.NotFound().Code);
    }

    [Fact]
    public async Task RemoveAsync_ClearsThePhotoAndDeletesTheFile()
    {
        _user.SetPhoto("users/jane/photo.jpg");

        var result = await _sut.RemoveAsync(_user.Id, TestContext.Current.CancellationToken);

        result.PhotoVersion.ShouldBeNull();
        _user.PhotoKey.ShouldBeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _fileStorage.Received(1).DeleteAsync("users/jane/photo.jpg", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveAsync_ForAnotherUser_IsForbiddenForRegularUsers()
    {
        var exception = await Should.ThrowAsync<ForbiddenException>(
            () => _sut.RemoveAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.NotAllowed().Code);
    }

    [Fact]
    public async Task OpenAsync_ReturnsTheStoredFile()
    {
        var file = new StoredFile(new MemoryStream(PngHeader), "image/png");
        _user.SetPhoto("users/jane/photo.png");
        _fileStorage.OpenReadAsync("users/jane/photo.png", Arg.Any<CancellationToken>()).Returns(file);

        var result = await _sut.OpenAsync(_user.Id, TestContext.Current.CancellationToken);

        result.ShouldBe(file);
    }

    [Fact]
    public async Task OpenAsync_WhenUserHasNoPhoto_OrDoesNotExist_ThrowsPhotoNotFound()
    {
        Guid[] ids = [_user.Id, Guid.NewGuid()];

        foreach (var id in ids)
        {
            var exception = await Should.ThrowAsync<NotFoundException>(
                () => _sut.OpenAsync(id, TestContext.Current.CancellationToken));
            exception.Code.ShouldBe(UserErrors.PhotoNotFound().Code);
        }
    }

    [Fact]
    public async Task OpenAsync_WhenTheFileIsMissingFromTheStorage_ThrowsPhotoNotFound()
    {
        _user.SetPhoto("users/jane/lost.png");

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => _sut.OpenAsync(_user.Id, TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.PhotoNotFound().Code);
    }

    private static PhotoUpload Upload(byte[] content) => new(new MemoryStream(content), content.Length);

    private static byte[] ReadAll(Stream stream)
    {
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    [Fact]
    public async Task RemoveAsync_WhenUserDoesNotExist_ThrowsNotFound()
    {
        _currentUser.IsAdmin.Returns(true);

        var exception = await Should.ThrowAsync<NotFoundException>(
            () => _sut.RemoveAsync(Guid.NewGuid(), TestContext.Current.CancellationToken));

        exception.Code.ShouldBe(UserErrors.NotFound().Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
