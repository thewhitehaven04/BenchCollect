namespace BenchCollect.Infrastructure.Csv;

/// <summary>Deterministic RFC 4180 writer: same rows, same bytes.</summary>
public static class CsvWriter
{
    public static string Write(IEnumerable<IReadOnlyList<string>> rows)
    {
        var text = new System.Text.StringBuilder();
        foreach (var row in rows)
        {
            text.AppendJoin(',', row.Select(Escape));
            text.Append('\n');
        }

        return text.ToString();
    }

    private static string Escape(string value)
    {
        if (value.IndexOfAny([',', '"', '\n', '\r']) < 0)
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
