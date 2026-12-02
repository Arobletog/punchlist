using TaskManager.Application.Abstractions;

namespace TaskManager.Infrastructure.Storage.Interfaces;

/// <summary>
/// Creates the <see cref="IFileStorage"/> for a cloud provider. The rest of the application only
/// ever sees <see cref="IFileStorage"/>; this is the one place that knows which providers exist.
/// </summary>
public interface IFileStorageFactory
{
    /// <summary>Creates the storage for the configured provider (<see cref="StorageOptions.Provider"/>).</summary>
    IFileStorage Create();

    IFileStorage Create(StorageProvider provider);
}
