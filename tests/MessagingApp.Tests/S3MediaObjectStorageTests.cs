using System.Net;
using System.Text;
using Amazon.S3;
using Amazon.S3.Model;
using MessagingApp.Api.Configuration;
using MessagingApp.Api.Services;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace MessagingApp.Tests;

public class S3MediaObjectStorageTests
{
    [Fact]
    public async Task StoreAndRangeRead_UsePrivateBucketObjectOperations()
    {
        var client = new Mock<IAmazonS3>(MockBehavior.Strict);
        client.Setup(s3 => s3.HeadBucketAsync(
                It.Is<HeadBucketRequest>(request =>
                    request.BucketName == "messaging-test"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HeadBucketResponse());

        PutObjectRequest? putRequest = null;
        client.Setup(s3 => s3.PutObjectAsync(
                It.IsAny<PutObjectRequest>(),
                It.IsAny<CancellationToken>()))
            .Callback<PutObjectRequest, CancellationToken>(
                (request, _) => putRequest = request)
            .ReturnsAsync(new PutObjectResponse());

        GetObjectRequest? getRequest = null;
        client.Setup(s3 => s3.GetObjectAsync(
                It.IsAny<GetObjectRequest>(),
                It.IsAny<CancellationToken>()))
            .Callback<GetObjectRequest, CancellationToken>(
                (request, _) => getRequest = request)
            .ReturnsAsync(new GetObjectResponse
            {
                ResponseStream = new MemoryStream(
                    Encoding.ASCII.GetBytes("3456")),
            });

        var storage = CreateStorage(client.Object);
        await using var upload = new MemoryStream(
            Encoding.ASCII.GetBytes("0123456789"));
        await storage.StoreAsync(
            "assets/owner/item.txt",
            upload,
            upload.Length,
            "text/plain");
        await using var download = new MemoryStream();
        var found = await storage.CopyToAsync(
            "assets/owner/item.txt",
            download,
            offset: 3,
            length: 4);
        await storage.CheckHealthAsync();

        Assert.True(found);
        Assert.NotNull(putRequest);
        Assert.Equal("messaging-test", putRequest.BucketName);
        Assert.Equal("assets/owner/item.txt", putRequest.Key);
        Assert.Equal("text/plain", putRequest.ContentType);
        Assert.NotNull(getRequest);
        Assert.Equal("bytes=3-6", getRequest.ByteRange.FormattedByteRange);
        Assert.Equal("3456", Encoding.ASCII.GetString(download.ToArray()));
        client.Verify(
            s3 => s3.HeadBucketAsync(
                It.IsAny<HeadBucketRequest>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(2));
        client.VerifyAll();
    }

    [Fact]
    public async Task AutoCreateBucket_CreatesOnlyWhenHeadReturnsNotFound()
    {
        var client = new Mock<IAmazonS3>(MockBehavior.Strict);
        client.Setup(s3 => s3.HeadBucketAsync(
                It.IsAny<HeadBucketRequest>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("missing")
            {
                StatusCode = HttpStatusCode.NotFound,
            });
        client.Setup(s3 => s3.PutBucketAsync(
                It.Is<PutBucketRequest>(request =>
                    request.BucketName == "messaging-test"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PutBucketResponse());

        var storage = CreateStorage(client.Object, autoCreateBucket: true);

        await storage.CheckHealthAsync();

        client.VerifyAll();
    }

    private static S3MediaObjectStorage CreateStorage(
        IAmazonS3 client,
        bool autoCreateBucket = false)
        => new(
            client,
            Options.Create(new MediaStorageSettings
            {
                Provider = MediaStorageSettings.S3Provider,
                Region = "us-east-1",
                BucketName = "messaging-test",
                AutoCreateBucket = autoCreateBucket,
            }));
}
