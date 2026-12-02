using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using TaskManager.Application.Abstractions;
using TaskManager.Application.Users;
using TaskManager.Domain.Entities;

namespace TaskManager.Application.Tests.Users;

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
            _users, _unitOfWork, _currentUser, _fileStorage, NullLogger<UserPhotoService>.Instance);
    }

    [Fact]
    public async Task UploadAsync_WithAPng_StoresItUnderANewKeyAndRemembersTheKey()
    {
        var result = await _sut.UploadAsync(_user.Id, Upload(PngHeader), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        _user.PhotoKey.ShouldNotBeNull();
        _user.PhotoKey.ShouldStartWith($"users/{_user.Id:N}/");
        _user.PhotoKey.ShouldEndWith(".png");
        result.Value!.PhotoVersion.ShouldBe(PhotoKeys.VersionOf(_user.PhotoKey));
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

        var result = await _sut.UploadAsync(_user.Id, Upload(PngHeader), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task UploadAsync_WithAFileThatIsNotAnImage_IsRejectedBeforeReachingTheStorage()
    {
        var script = "<script>alert(1)</script>"u8.ToArray();

        var result = await _sut.UploadAsync(_user.Id, Upload(script), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(UserErrors.PhotoFormatNotSupported);
        _user.PhotoKey.ShouldBeNull();
        await _fileStorage.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UploadAsync_WithAnEmptyFile_IsRejected()
    {
        var result = await _sut.UploadAsync(_user.Id, Upload([]), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(UserErrors.PhotoEmpty);
    }

    [Fact]
    public async Task UploadAsync_WithADeclaredSizeOverTheLimit_IsRejectedWithoutReadingTheContent()
    {
        var content = Substitute.For<Stream>();

        var result = await _sut.UploadAsync(
            _user.Id, new PhotoUpload(content, PhotoRules.MaxSizeBytes + 1), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(UserErrors.PhotoTooLarge);
        content.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task UploadAsync_WhenTheContentIsLargerThanItsDeclaredSize_IsRejected()
    {
        var oversized = new byte[PhotoRules.MaxSizeBytes + 10];
        PngHeader.CopyTo(oversized, 0);

        var result = await _sut.UploadAsync(
            _user.Id, new PhotoUpload(new MemoryStream(oversized), Length: 100), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(UserErrors.PhotoTooLarge);
        await _fileStorage.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UploadAsync_ForAnotherUser_IsForbiddenForRegularUsers()
    {
        var result = await _sut.UploadAsync(Guid.NewGuid(), Upload(PngHeader), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(UserErrors.NotAllowed);
        await _fileStorage.DidNotReceiveWithAnyArgs().UploadAsync(default!, default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UploadAsync_ForAnotherUser_IsAllowedForAdministrators()
    {
        var other = User.Create("john@example.com", "John Roe", "hashed");
        _users.GetByIdAsync(other.Id, Arg.Any<CancellationToken>()).Returns(other);
        _currentUser.IsAdmin.Returns(true);

        var result = await _sut.UploadAsync(other.Id, Upload(PngHeader), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        other.PhotoKey.ShouldNotBeNull();
    }

    [Fact]
    public async Task UploadAsync_WhenUserDoesNotExist_ReturnsNotFound()
    {
        _currentUser.IsAdmin.Returns(true);

        var result = await _sut.UploadAsync(Guid.NewGuid(), Upload(PngHeader), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(UserErrors.NotFound);
    }

    [Fact]
    public async Task RemoveAsync_ClearsThePhotoAndDeletesTheFile()
    {
        _user.SetPhoto("users/jane/photo.jpg");

        var result = await _sut.RemoveAsync(_user.Id, TestContext.Current.CancellationToken);

        result.Value!.PhotoVersion.ShouldBeNull();
        _user.PhotoKey.ShouldBeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _fileStorage.Received(1).DeleteAsync("users/jane/photo.jpg", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveAsync_ForAnotherUser_IsForbiddenForRegularUsers()
    {
        var result = await _sut.RemoveAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        result.Error.ShouldBe(UserErrors.NotAllowed);
    }

    [Fact]
    public async Task OpenAsync_ReturnsTheStoredFile()
    {
        var file = new StoredFile(new MemoryStream(PngHeader), "image/png");
        _user.SetPhoto("users/jane/photo.png");
        _fileStorage.OpenReadAsync("users/jane/photo.png", Arg.Any<CancellationToken>()).Returns(file);

        var result = await _sut.OpenAsync(_user.Id, TestContext.Current.CancellationToken);

        result.Value.ShouldBe(file);
    }

    [Fact]
    public async Task OpenAsync_WhenUserHasNoPhoto_OrDoesNotExist_ReturnsNotFound()
    {
        (await _sut.OpenAsync(_user.Id, TestContext.Current.CancellationToken)).Error.ShouldBe(UserErrors.PhotoNotFound);
        (await _sut.OpenAsync(Guid.NewGuid(), TestContext.Current.CancellationToken)).Error.ShouldBe(UserErrors.PhotoNotFound);
    }

    [Fact]
    public async Task OpenAsync_WhenTheFileIsMissingFromTheStorage_ReturnsNotFound()
    {
        _user.SetPhoto("users/jane/lost.png");

        var result = await _sut.OpenAsync(_user.Id, TestContext.Current.CancellationToken);

        result.Error.ShouldBe(UserErrors.PhotoNotFound);
    }

    private static PhotoUpload Upload(byte[] content) => new(new MemoryStream(content), content.Length);

    private static byte[] ReadAll(Stream stream)
    {
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
