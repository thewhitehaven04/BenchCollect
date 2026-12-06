namespace BenchCollect.Application.Sources.Ports;

/// <summary>Result keys from one quarter index page.</summary>
public interface IIndexReader
{
    IReadOnlyList<string> ReadResultKeys(string html);
}
