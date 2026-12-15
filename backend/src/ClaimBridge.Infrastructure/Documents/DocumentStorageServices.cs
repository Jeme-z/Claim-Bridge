using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using ClaimBridge.Application.Common.Options;
using ClaimBridge.Application.Documents;
using ClaimBridge.Domain.Common;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ClaimBridge.Infrastructure.Documents;

public sealed class RoutingDocumentStorageService : IDocumentStorageService
{
    private readonly IOptions<StorageOptions> _options;
    private readonly IHostEnvironment _environment;

    public RoutingDocumentStorageService(
        IOptions<StorageOptions> options,
        IHostEnvironment environment)
    {
        _options = options;
        _environment = environment;
    }

    public Task SaveAsync(string storageKey, Stream content, string contentType, CancellationToken ct = default)
    {
        return UseS3()
            ? SaveToS3Async(storageKey, content, contentType, ct)
            : SaveToLocalAsync(storageKey, content, ct);
    }

    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct = default)
    {
        return UseS3()
            ? OpenFromS3Async(storageKey, ct)
            : OpenFromLocalAsync(storageKey);
    }

    public Task DeleteIfExistsAsync(string storageKey, CancellationToken ct = default)
    {
        return UseS3()
            ? DeleteFromS3Async(storageKey, ct)
            : DeleteFromLocalAsync(storageKey);
    }

    private bool UseS3() =>
        string.Equals(_options.Value.Provider, "S3", StringComparison.OrdinalIgnoreCase)
        && (!string.IsNullOrWhiteSpace(_options.Value.ServiceUrl)
            || !string.IsNullOrWhiteSpace(_options.Value.Region));

    private AmazonS3Client CreateS3Client()
    {
        var opts = _options.Value;
        var config = new AmazonS3Config
        {
            ForcePathStyle = opts.ForcePathStyle
        };

        if (!string.IsNullOrWhiteSpace(opts.ServiceUrl))
        {
            config.ServiceURL = opts.ServiceUrl;
        }

        if (!string.IsNullOrWhiteSpace(opts.Region))
        {
            config.RegionEndpoint = Amazon.RegionEndpoint.GetBySystemName(opts.Region);
        }

        if (!string.IsNullOrWhiteSpace(opts.AccessKey) && !string.IsNullOrWhiteSpace(opts.SecretKey))
        {
            return new AmazonS3Client(new BasicAWSCredentials(opts.AccessKey, opts.SecretKey), config);
        }

        // Supports IAM roles / environment credential chain in cloud hosting
        return new AmazonS3Client(config);
    }

    private async Task SaveToS3Async(string storageKey, Stream content, string contentType, CancellationToken ct)
    {
        using var client = CreateS3Client();
        var bucket = _options.Value.BucketName;

        if (!await AmazonS3Util.DoesS3BucketExistV2Async(client, bucket))
        {
            await client.PutBucketAsync(new PutBucketRequest { BucketName = bucket }, ct);
        }

        await client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = bucket,
            Key = storageKey,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false
        }, ct);
    }

    private async Task<Stream> OpenFromS3Async(string storageKey, CancellationToken ct)
    {
        using var client = CreateS3Client();
        var response = await client.GetObjectAsync(new GetObjectRequest
        {
            BucketName = _options.Value.BucketName,
            Key = storageKey
        }, ct);

        var ms = new MemoryStream();
        await response.ResponseStream.CopyToAsync(ms, ct);
        ms.Position = 0;
        return ms;
    }

    private async Task DeleteFromS3Async(string storageKey, CancellationToken ct)
    {
        using var client = CreateS3Client();
        await client.DeleteObjectAsync(_options.Value.BucketName, storageKey, ct);
    }

    private string ResolveSafeLocalPath(string storageKey)
    {
        var configuredRoot = _options.Value.LocalRootPath;
        var rootPath = Path.IsPathRooted(configuredRoot)
            ? Path.GetFullPath(configuredRoot)
            : Path.GetFullPath(Path.Combine(_environment.ContentRootPath, configuredRoot));

        var fullPath = Path.GetFullPath(Path.Combine(rootPath, storageKey));
        if (!fullPath.StartsWith(rootPath + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new BusinessRuleException("Invalid document storage key.", "invalid_storage_key");
        }
        return fullPath;
    }

    private async Task SaveToLocalAsync(string storageKey, Stream content, CancellationToken ct)
    {
        var fullPath = ResolveSafeLocalPath(storageKey);
        var directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);

        await using var fileStream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(fileStream, ct);
    }

    private Task<Stream> OpenFromLocalAsync(string storageKey)
    {
        var fullPath = ResolveSafeLocalPath(storageKey);
        if (!File.Exists(fullPath))
        {
            throw new NotFoundException("Stored document binary was not found.", "document_blob_missing");
        }

        Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult(stream);
    }

    private Task DeleteFromLocalAsync(string storageKey)
    {
        var fullPath = ResolveSafeLocalPath(storageKey);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
        return Task.CompletedTask;
    }
}
