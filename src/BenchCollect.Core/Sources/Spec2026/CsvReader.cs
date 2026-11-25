namespace BenchCollect.Core.Sources.Spec2026;

/// <summary>Malformed CSV: unclosed quote, or a row that cannot be understood.</summary>
public sealed class SpecCsvFormatException(string message) : Exception(message);

/// <summary>
/// Minimal RFC 4180 reader. SPEC uses quoted fields containing commas and
/// doubled quotes; the truncated fixture must fail here rather than produce a
/// short row that later looks plausible.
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
            throw new SpecCsvFormatException($"unclosed quote, file ends inside row {rowNumber}");
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            rows.Add(fields);
        }

        return rows;
    }
}
