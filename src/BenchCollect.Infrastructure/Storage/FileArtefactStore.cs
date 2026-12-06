using BenchCollect.Application.Frontier.Ports;

namespace BenchCollect.Infrastructure.Storage;

/// <summary>Local directory behind the object-store key. First backend, not the model.</summary>
public sealed class FileArtefactStore(string root) : IArtefactStore
{
    public async Task<string> SaveAsync(
        string url,
        ReadOnlyMemory<byte> bytes,
        CancellationToken cancellationToken = default)
    {
        var key = KeyFor(url);
        var path = Path.Combine(root, key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        if (File.Exists(path))
        {
            var existing = await File.ReadAllBytesAsync(path, cancellationToken);
            if (!existing.AsSpan().SequenceEqual(bytes.Span))
            {
                throw new InvalidOperationException($"raw cache already holds different bytes for {key}");
            }

            return key;
        }

        await File.WriteAllBytesAsync(path, bytes.ToArray(), cancellationToken);
        return key;
    }

    public Task<ReadOnlyMemory<byte>> ReadAsync(string key, CancellationToken cancellationToken = default) =>
        ReadFileAsync(Path.Combine(root, key), cancellationToken);

    public string KeyFor(string url) => ArtefactKeys.For(url);

    private static async Task<ReadOnlyMemory<byte>> ReadFileAsync(
        string path,
        CancellationToken cancellationToken) =>
        await File.ReadAllBytesAsync(path, cancellationToken);
}
