using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using TaskManager.Infrastructure.Storage;

namespace TaskManager.Infrastructure.Tests.Storage;

/// <summary>
/// Checks how the storage talks to the AWS SDK (the client is mocked; nothing leaves the machine).
/// The real round trip is exercised against an S3 emulator when the application runs locally.
/// </summary>
public class S3FileStorageTests
{
    private const string Bucket = "photos";
    private const string Key = "users/abc/photo.png";

    private readonly IAmazonS3 _client = Substitute.For<IAmazonS3>();
    private readonly S3FileStorage _sut;

    public S3FileStorageTests() => _sut = new S3FileStorage(_client, Bucket);

    [Fact]
    public async Task UploadAsync_PutsTheObjectInTheBucketWithItsContentType()
    {
        using var content = new MemoryStream([1, 2, 3]);

        await _sut.UploadAsync(Key, content, "image/png", TestContext.Current.CancellationToken);

        await _client.Received(1).PutObjectAsync(
            Arg.Is<PutObjectRequest>(request =>
                request.BucketName == Bucket &&
                request.Key == Key &&
                request.ContentType == "image/png" &&
                request.InputStream == content &&
                request.AutoCloseStream == false),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OpenReadAsync_ReturnsTheObjectStreamAndContentType()
    {
        var stream = new MemoryStream([1, 2, 3]);
        var response = new GetObjectResponse { ResponseStream = stream };
        response.Headers.ContentType = "image/png";
        _client.GetObjectAsync(Bucket, Key, Arg.Any<CancellationToken>()).Returns(response);

        var file = await _sut.OpenReadAsync(Key, TestContext.Current.CancellationToken);

        file.ShouldNotBeNull();
        file.Content.ShouldBeSameAs(stream);
        file.ContentType.ShouldBe("image/png");
    }

    [Fact]
    public async Task OpenReadAsync_WhenTheObjectDoesNotExist_ReturnsNull()
    {
        _client.GetObjectAsync(Bucket, Key, Arg.Any<CancellationToken>())
            .ThrowsAsync(new AmazonS3Exception("Not found") { StatusCode = HttpStatusCode.NotFound });

        (await _sut.OpenReadAsync(Key, TestContext.Current.CancellationToken)).ShouldBeNull();
    }

    [Fact]
    public async Task OpenReadAsync_WhenS3FailsForAnotherReason_LetsTheErrorThrough()
    {
        _client.GetObjectAsync(Bucket, Key, Arg.Any<CancellationToken>())
            .ThrowsAsync(new AmazonS3Exception("Access denied") { StatusCode = HttpStatusCode.Forbidden });

        await Should.ThrowAsync<AmazonS3Exception>(() => _sut.OpenReadAsync(Key, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DeleteAsync_DeletesTheObjectFromTheBucket()
    {
        await _sut.DeleteAsync(Key, TestContext.Current.CancellationToken);

        await _client.Received(1).DeleteObjectAsync(Bucket, Key, Arg.Any<CancellationToken>());
    }
}
