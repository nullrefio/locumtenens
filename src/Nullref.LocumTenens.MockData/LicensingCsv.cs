using System.Globalization;
using System.Text;

namespace Nullref.LocumTenens.MockData;

/// <summary>
/// A parsed CSV file: its name (for error messages), its header row and its records. See
/// <see cref="LicensingCsv.Parse"/>.
/// </summary>
internal sealed class CsvTable
{
    public CsvTable(string fileName, string[] header, List<CsvRecord> records)
    {
        FileName = fileName;
        Header = header;
        Records = records;
    }

    public string FileName { get; }
    public string[] Header { get; }
    public List<CsvRecord> Records { get; }
}

/// <summary>
/// One CSV record. <see cref="Line"/> is the 1-based line the record <i>starts</i> on, so every
/// error names the file and the line a person can open. All accessors throw
/// <see cref="InvalidDataException"/> on bad data and never return a guess.
/// </summary>
internal sealed class CsvRecord
{
    private readonly CsvTable _table;
    private readonly string[] _fields;

    public CsvRecord(CsvTable table, int line, string[] fields)
    {
        _table = table;
        Line = line;
        _fields = fields;
    }

    public int Line { get; }

    public InvalidDataException Error(string message) =>
        new($"{_table.FileName} line {Line}: {message}");

    /// <summary>The trimmed value of a column, or null when it is blank.</summary>
    public string? Optional(string column)
    {
        var index = Array.IndexOf(_table.Header, column);
        if (index < 0) throw Error($"column '{column}' is not in the header.");
        if (index >= _fields.Length) return null;
        var value = _fields[index].Trim();
        return value.Length == 0 ? null : value;
    }

    public string Required(string column, int? maxLength = null)
    {
        var value = Optional(column) ?? throw Error($"column '{column}' is required but blank.");
        return CheckLength(column, value, maxLength);
    }

    public string? OptionalText(string column, int maxLength)
    {
        var value = Optional(column);
        return value is null ? null : CheckLength(column, value, maxLength);
    }

    public T RequiredEnum<T>(string column) where T : struct, Enum
    {
        var value = Required(column);
        // Exact member name only: a numeric string or a different casing is a typo, not a value.
        if (Array.IndexOf(Enum.GetNames<T>(), value) < 0)
            throw Error($"column '{column}' has unknown {typeof(T).Name} value '{value}' (expected one of {string.Join(", ", Enum.GetNames<T>())}).");
        return Enum.Parse<T>(value);
    }

    public DateTime RequiredDate(string column) =>
        OptionalDate(column) ?? throw Error($"column '{column}' is required but blank.");

    public DateTime? OptionalDate(string column)
    {
        var value = Optional(column);
        if (value is null) return null;
        if (!DateTime.TryParseExact(
                value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date))
            throw Error($"column '{column}' has '{value}', expected a date as yyyy-MM-dd.");
        return DateTime.SpecifyKind(date, DateTimeKind.Utc);
    }

    /// <summary>A true/false column where blank means "not recorded", stored as null.</summary>
    public bool? OptionalBool(string column)
    {
        var value = Optional(column);
        if (string.IsNullOrEmpty(value)) return null;
        return value switch
        {
            "true" => true,
            "false" => false,
            _ => throw Error($"column '{column}' has '{value}', expected true, false or blank."),
        };
    }

    public bool RequiredBool(string column)
    {
        var value = Required(column);
        return value switch
        {
            "true" => true,
            "false" => false,
            _ => throw Error($"column '{column}' has '{value}', expected true or false."),
        };
    }

    public int? OptionalInt(string column)
    {
        var value = Optional(column);
        if (value is null) return null;
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            throw Error($"column '{column}' has '{value}', expected a whole number.");
        return number;
    }

    public decimal? OptionalDecimal(string column)
    {
        var value = Optional(column);
        if (value is null) return null;
        if (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
            throw Error($"column '{column}' has '{value}', expected a number such as 125 or 125.50.");
        return number;
    }

    /// <summary>A coordinate: like <see cref="OptionalDecimal"/> but a leading minus is allowed (west and south are negative).</summary>
    public double? OptionalCoordinate(string column)
    {
        var value = Optional(column);
        if (value is null) return null;
        if (!double.TryParse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
            throw Error($"column '{column}' has '{value}', expected a coordinate such as 40.7128 or -74.006.");
        return number;
    }

    private string CheckLength(string column, string value, int? maxLength)
    {
        if (maxLength is { } max && value.Length > max)
            throw Error($"column '{column}' is {value.Length} characters, the limit is {max}.");
        return value;
    }
}

/// <summary>
/// A small RFC 4180 reader for the curated licensing CSVs. No NuGet dependency: the repo uses no
/// CSV library and the files are small, hand-edited reference data.
/// </summary>
internal static class LicensingCsv
{
    /// <summary>
    /// Parses <paramref name="text"/>: comma-separated, fields optionally wrapped in double quotes
    /// (a quoted field may contain commas, line breaks and <c>""</c> for a quote), CRLF or LF
    /// line ends, optional UTF-8 BOM, blank lines ignored. The first record is the header and must
    /// contain exactly <paramref name="expectedHeader"/>, in order. A record with more fields than
    /// the header is an error; one with fewer is padded with blanks.
    /// </summary>
    /// <exception cref="InvalidDataException">Malformed quoting, a wrong header or a ragged record,
    /// with the file name and line in the message.</exception>
    public static CsvTable Parse(string fileName, string text, string[] expectedHeader)
    {
        var rows = ReadRows(fileName, text);
        if (rows.Count == 0)
            throw new InvalidDataException($"{fileName} line 1: the file is empty; expected header '{string.Join(",", expectedHeader)}'.");

        var header = rows[0].Fields.Select(x => x.Trim()).ToArray();
        if (!header.SequenceEqual(expectedHeader, StringComparer.Ordinal))
            throw new InvalidDataException(
                $"{fileName} line {rows[0].Line}: header is '{string.Join(",", header)}', expected '{string.Join(",", expectedHeader)}'.");

        var records = new List<CsvRecord>();
        var table = new CsvTable(fileName, header, records);
        foreach (var (line, fields) in rows.Skip(1))
        {
            if (fields.Length > header.Length)
                throw new InvalidDataException(
                    $"{fileName} line {line}: {fields.Length} fields but the header has {header.Length}; a field containing a comma must be double-quoted.");
            records.Add(new CsvRecord(table, line, fields));
        }

        return table;
    }

    private static List<(int Line, string[] Fields)> ReadRows(string fileName, string text)
    {
        if (text.Length > 0 && text[0] == '﻿') text = text[1..];

        var rows = new List<(int, string[])>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var line = 1;
        var recordLine = 1;
        var inQuotes = false;
        var fieldWasQuoted = false;
        var recordHasContent = false;

        void EndField()
        {
            fields.Add(field.ToString());
            field.Clear();
            fieldWasQuoted = false;
        }

        void EndRecord()
        {
            EndField();
            // A line holding nothing at all is a blank line, not a record of one empty field.
            if (recordHasContent) rows.Add((recordLine, fields.ToArray()));
            fields.Clear();
            recordHasContent = false;
        }

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    if (c == '\n') line++;
                    field.Append(c);
                }

                continue;
            }

            switch (c)
            {
                case '"':
                    if (field.Length > 0 && !fieldWasQuoted)
                        throw new InvalidDataException($"{fileName} line {line}: a double quote in the middle of an unquoted field; quote the whole field and double the inner quotes.");
                    if (fieldWasQuoted)
                        throw new InvalidDataException($"{fileName} line {line}: text after a closing quote.");
                    inQuotes = true;
                    fieldWasQuoted = true;
                    recordHasContent = true;
                    break;
                case ',':
                    EndField();
                    recordHasContent = true;
                    break;
                case '\r':
                    break;
                case '\n':
                    EndRecord();
                    line++;
                    recordLine = line;
                    break;
                default:
                    if (fieldWasQuoted && !char.IsWhiteSpace(c))
                        throw new InvalidDataException($"{fileName} line {line}: text after a closing quote.");
                    if (!char.IsWhiteSpace(c)) recordHasContent = true;
                    if (!fieldWasQuoted) field.Append(c);
                    break;
            }
        }

        if (inQuotes)
            throw new InvalidDataException($"{fileName} line {recordLine}: a quoted field is never closed.");
        EndRecord();
        return rows;
    }
}
