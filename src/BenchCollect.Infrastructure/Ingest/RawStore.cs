namespace BenchCollect.Infrastructure.Ingest;

/// <summary>
/// Raw payload cache. The key is an object-store key, not a local path: a second
/// worker on another machine must be able to resolve the same value.
/// </summary>
public interface IRawStore
{
    Task<string> SaveAsync(string url, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default);

    Task<ReadOnlyMemory<byte>> ReadAsync(string key, CancellationToken cancellationToken = default);
}

/// <summary>One key scheme for the loader and the worker.</summary>
public static class RawStoreKeys
{
    public static string For(string url)
    {
        var uri = new Uri(url);
        var segments = uri.AbsolutePath.Trim('/').Split('/');
        var tail = segments.Length >= 2 ? segments[^2..] : segments;
        return Path.Combine(uri.Host, Path.Combine(tail));
    }
}

/// <summary>Local directory behind the object-store key. First backend, not the model.</summary>
public sealed class LocalRawStore(string root) : IRawStore
{
    public async Task<string> SaveAsync(
        string url,
        ReadOnlyMemory<byte> bytes,
        CancellationToken cancellationToken = default)
    {
        var key = RawStoreKeys.For(url);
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

    private static async Task<ReadOnlyMemory<byte>> ReadFileAsync(string path, CancellationToken cancellationToken) =>
        await File.ReadAllBytesAsync(path, cancellationToken);
}
