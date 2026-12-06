namespace BenchCollect.Infrastructure.Csv;

/// <summary>Malformed CSV: an unclosed quote.</summary>
public sealed class CsvFormatException(string message) : Exception(message);

/// <summary>
/// Minimal RFC 4180 reader. Quoted fields may contain commas, newlines and
/// doubled quotes. An unclosed quote fails loudly rather than yielding a short
/// row that later looks plausible.
/// </summary>
public static class CsvReader
{
    public static IReadOnlyList<IReadOnlyList<string>> Read(string text)
    {
        var rows = new List<IReadOnlyList<string>>();
        var fields = new List<string>();
        var field = new System.Text.StringBuilder();
        var inQuotes = false;
        var rowNumber = 1;
        var i = 0;

        if (text.StartsWith('\uFEFF'))
        {
            i = 1;
        }

        while (i < text.Length)
        {
            var c = text[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i += 2;
                        continue;
                    }

                    inQuotes = false;
                    i++;
                    continue;
                }

                if (c == '\n')
                {
                    rowNumber++;
                }

                field.Append(c);
                i++;
                continue;
            }

            switch (c)
            {
                case '"':
                    inQuotes = true;
                    i++;
                    break;
                case ',':
                    fields.Add(field.ToString());
                    field.Clear();
                    i++;
                    break;
                case '\r':
                    i++;
                    break;
                case '\n':
                    fields.Add(field.ToString());
                    field.Clear();
                    rows.Add(fields);
                    fields = [];
                    rowNumber++;
                    i++;
                    break;
                default:
                    field.Append(c);
                    i++;
                    break;
            }
        }

        if (inQuotes)
        {
            throw new CsvFormatException($"unclosed quote, file ends inside row {rowNumber}");
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            rows.Add(fields);
        }

        return rows;
    }
}
