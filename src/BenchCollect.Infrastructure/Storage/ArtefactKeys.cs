namespace BenchCollect.Infrastructure.Storage;

/// <summary>One key scheme for the loader and the artefact store.</summary>
public static class ArtefactKeys
{
    public static string For(string url)
    {
        var uri = new Uri(url);
        var segments = uri.AbsolutePath.Trim('/').Split('/');
        var tail = segments.Length >= 2 ? segments[^2..] : segments;
        return Path.Combine(uri.Host, Path.Combine(tail));
    }
}
