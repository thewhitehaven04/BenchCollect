namespace BenchCollect.Application.Frontier.Ports;

/// <summary>
/// Raw payload cache. The key is an object-store key, not a local path: a second
/// worker on another machine must be able to resolve the same value.
/// </summary>
public interface IArtefactStore
{
    Task<string> SaveAsync(
        string url,
        ReadOnlyMemory<byte> bytes,
        CancellationToken cancellationToken = default);

    Task<ReadOnlyMemory<byte>> ReadAsync(string key, CancellationToken cancellationToken = default);

    string KeyFor(string url);
}
