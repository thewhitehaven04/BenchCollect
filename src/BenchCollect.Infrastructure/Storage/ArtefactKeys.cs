namespace BenchCollect.Infrastructure.Storage;

/// <summary>One key scheme for the loader and the artefact store.</summary>
public static class ArtefactKeys
{
    public static string For(string url)
    {
        var uri = new Uri(url);
        var path = uri.AbsolutePath.Trim('/');

        // A directory URL and its children must not share a path: the cache writes a
        // directory for the quarter and a file per result below it.
        if (uri.AbsolutePath.EndsWith('/'))
        {
            path = path.Length == 0 ? "index.html" : Path.Combine(path, "index.html");
        }

        return Path.Combine(uri.Host, path);
    }
}
