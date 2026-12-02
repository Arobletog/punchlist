using Shouldly;
using TaskManager.Application.Features.Users;
using TaskManager.Application.Features.Users.Models;

namespace TaskManager.Application.Tests.Features.Users;

public class PhotoRulesTests
{
    [Fact]
    public void DetectFormat_RecognisesJpeg()
    {
        PhotoRules.DetectFormat([0xFF, 0xD8, 0xFF, 0xE1, 0x00])
            .ShouldBe(new ImageFormat("image/jpeg", "jpg"));
    }

    [Fact]
    public void DetectFormat_RecognisesPng()
    {
        PhotoRules.DetectFormat([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00])
            .ShouldBe(new ImageFormat("image/png", "png"));
    }

    [Fact]
    public void DetectFormat_RecognisesWebP()
    {
        byte[] content = [.. "RIFF"u8, 0x24, 0x00, 0x00, 0x00, .. "WEBP"u8, .. "VP8 "u8];

        PhotoRules.DetectFormat(content).ShouldBe(new ImageFormat("image/webp", "webp"));
    }

    [Fact]
    public void DetectFormat_RejectsOtherRiffFiles()
    {
        byte[] wave = [.. "RIFF"u8, 0x24, 0x00, 0x00, 0x00, .. "WAVE"u8];

        PhotoRules.DetectFormat(wave).ShouldBeNull();
    }

    [Theory]
    [InlineData("GIF89a")]
    [InlineData("<svg xmlns='http://www.w3.org/2000/svg'/>")]
    [InlineData("%PDF-1.7")]
    [InlineData("")]
    public void DetectFormat_RejectsEverythingElse(string content)
    {
        PhotoRules.DetectFormat(System.Text.Encoding.ASCII.GetBytes(content)).ShouldBeNull();
    }

    [Fact]
    public void PhotoKeys_Create_IsUniquePerUpload_AndScopedToTheUser()
    {
        var userId = Guid.NewGuid();
        var format = new ImageFormat("image/png", "png");

        var first = PhotoKeys.Create(userId, format);
        var second = PhotoKeys.Create(userId, format);

        first.ShouldNotBe(second);
        first.ShouldStartWith($"users/{userId:N}/");
        first.ShouldEndWith(".png");
    }

    [Fact]
    public void PhotoKeys_VersionOf_IsTheFileNameWithoutExtension()
    {
        PhotoKeys.VersionOf("users/abc/0123abcd.webp").ShouldBe("0123abcd");
        PhotoKeys.VersionOf(null).ShouldBeNull();
    }
}
