namespace TaskManager.Infrastructure.Storage.Interfaces;

/// <summary>A storage whose bucket or container can be created on demand.</summary>
public interface IProvisionableStorage
{
    Task EnsureCreatedAsync(CancellationToken cancellationToken);
}
