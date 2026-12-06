using BenchCollect.Infrastructure.Csv;

namespace BenchCollect.Tests;

public sealed class CsvReaderTests
{
    [Fact]
    public void Keeps_a_comma_inside_a_quoted_field()
    {
        var row = Assert.Single(CsvReader.Read("\"a,b\",c"));

        Assert.Equal(["a,b", "c"], row);
    }

    [Fact]
    public void Keeps_a_newline_inside_a_quoted_field()
    {
        var row = Assert.Single(CsvReader.Read("\"a\nb\",c"));

        Assert.Equal(["a\nb", "c"], row);
    }

    [Fact]
    public void Unescapes_a_doubled_quote_inside_a_quoted_field()
    {
        var row = Assert.Single(CsvReader.Read("\"a\"\"b\",c"));

        Assert.Equal(["a\"b", "c"], row);
    }

    [Fact]
    public void Drops_the_carriage_return_of_a_crlf_row_break()
    {
        var row = Assert.Single(CsvReader.Read("a,b\r\n"));

        Assert.Equal(["a", "b"], row);
        Assert.DoesNotContain('\r', row[0]);
        Assert.DoesNotContain('\r', row[1]);
    }

    [Fact]
    public void Strips_a_byte_order_mark_from_the_first_field()
    {
        var row = Assert.Single(CsvReader.Read("\uFEFFa,b"));

        Assert.Equal("a", row[0]);
    }

    [Fact]
    public void Keeps_an_empty_field_after_a_trailing_comma()
    {
        var row = Assert.Single(CsvReader.Read("a,b,"));

        Assert.Equal(["a", "b", ""], row);
    }

    [Fact]
    public void Reads_a_blank_line_as_a_row_with_one_empty_field()
    {
        var rows = CsvReader.Read("a\n\nb");

        Assert.Equal(3, rows.Count);
        Assert.Equal(["a"], rows[0]);
        Assert.Equal([""], rows[1]);
        Assert.Equal(["b"], rows[2]);
    }

    [Fact]
    public void Rejects_text_that_ends_inside_a_quote()
    {
        Assert.Throws<CsvFormatException>(() => CsvReader.Read("\"a,b\nc"));
    }
}
