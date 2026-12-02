using Microsoft.Extensions.Options;
using Shouldly;
using TaskManager.Infrastructure.Storage;

namespace TaskManager.Infrastructure.Tests.Storage;

public class FileStorageFactoryTests
{
    private static readonly AwsS3Options Aws = new()
    {
        BucketName = "photos",
        Region = "us-east-1",
        ServiceUrl = "http://localhost:4566",
        AccessKey = "test",
        SecretKey = "test"
    };

    private static readonly AzureBlobOptions Azure = new()
    {
        ConnectionString = "UseDevelopmentStorage=true",
        ContainerName = "photos"
    };

    [Fact]
    public void Options_UseAwsWhenNoProviderIsConfigured()
    {
        new StorageOptions().Provider.ShouldBe(StorageProvider.Aws);
    }

    [Fact]
    public void Create_WithoutAConfiguredProvider_ReturnsTheS3Storage()
    {
        var factory = CreateFactory(new StorageOptions { Aws = Aws, Azure = Azure });

        factory.Create().ShouldBeOfType<S3FileStorage>();
    }

    [Fact]
    public void Create_WhenAzureIsConfigured_ReturnsTheBlobStorage()
    {
        var factory = CreateFactory(new StorageOptions { Provider = StorageProvider.Azure, Aws = Aws, Azure = Azure });

        factory.Create().ShouldBeOfType<AzureBlobFileStorage>();
    }

    [Theory]
    [InlineData(StorageProvider.Aws, typeof(S3FileStorage))]
    [InlineData(StorageProvider.Azure, typeof(AzureBlobFileStorage))]
    public void Create_ForAnExplicitProvider_IgnoresTheConfiguredDefault(StorageProvider provider, Type expected)
    {
        var factory = CreateFactory(new StorageOptions { Aws = Aws, Azure = Azure });

        factory.Create(provider).ShouldBeOfType(expected);
    }

    [Fact]
    public void Create_WithAwsCredentialsFromTheDefaultChain_DoesNotNeedStaticKeys()
    {
        var options = new StorageOptions { Aws = new AwsS3Options { BucketName = "photos", Region = "eu-west-1" } };

        CreateFactory(options).Create().ShouldBeOfType<S3FileStorage>();
    }

    [Fact]
    public void Create_ForAws_WithoutABucketName_FailsWithTheNameOfTheMissingSetting()
    {
        var factory = CreateFactory(new StorageOptions());

        Should.Throw<InvalidOperationException>(() => factory.Create())
            .Message.ShouldContain("Storage:Aws:BucketName");
    }

    [Theory]
    [InlineData("", "photos", "Storage:Azure:ConnectionString")]
    [InlineData("UseDevelopmentStorage=true", "", "Storage:Azure:ContainerName")]
    public void Create_ForAzure_WithIncompleteSettings_FailsWithTheNameOfTheMissingSetting(
        string connectionString,
        string containerName,
        string missingSetting)
    {
        var factory = CreateFactory(new StorageOptions
        {
            Provider = StorageProvider.Azure,
            Azure = new AzureBlobOptions { ConnectionString = connectionString, ContainerName = containerName }
        });

        Should.Throw<InvalidOperationException>(() => factory.Create()).Message.ShouldContain(missingSetting);
    }

    [Fact]
    public void Create_ForAnUnknownProvider_IsNotSupported()
    {
        var factory = CreateFactory(new StorageOptions { Aws = Aws, Azure = Azure });

        Should.Throw<NotSupportedException>(() => factory.Create((StorageProvider)42));
    }

    private static FileStorageFactory CreateFactory(StorageOptions options) => new(Options.Create(options));
}
