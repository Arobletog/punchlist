namespace TaskManager.Application.Abstractions;

/// <summary>Where the current request comes from. Implemented by the host (the web API).</summary>
public interface IRequestContext
{
    ClientInfo Client { get; }
}
