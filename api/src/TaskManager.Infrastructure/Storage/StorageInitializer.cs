using Microsoft.Extensions.Logging;
using TaskManager.Application.Abstractions;
using TaskManager.Infrastructure.Storage.Interfaces;

namespace TaskManager.Infrastructure.Storage;

/// <summary>
/// Creates the bucket or container when it is missing. A convenience for local development against an
/// emulator; in a real environment the bucket is provisioned by infrastructure code, not by the API.
/// </summary>
public sealed class StorageInitializer(IFileStorage storage, ILogger<StorageInitializer> logger)
{
    public async Task EnsureCreatedAsync(CancellationToken cancellationToken = default)
    {
        if (storage is not IProvisionableStorage provisionable)
        {
            return;
        }

        try
        {
            await provisionable.EnsureCreatedAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Not fatal: everything except photo uploads keeps working without the storage.
            logger.LogWarning(exception, "The file storage is not reachable; photo uploads will fail until it is.");
        }
    }
}
