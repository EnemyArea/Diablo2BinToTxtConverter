using System.Globalization;

namespace Diablo2BinToTxtConverter.Layouts;

/// <summary>
/// All known table layouts. A .bin says nothing about its own columns, so everything the converter knows
/// about them comes from layouts-1.14d.tsv, one column per line. A mod that changed the game's records
/// can bring its own file of the same format, whose tables replace the built-in ones.
/// </summary>
internal sealed class LayoutCatalog
{
    private const string BuiltInResource = "layouts-1.14d.tsv";

    private readonly Dictionary<string, TableLayout> _tables = new(StringComparer.OrdinalIgnoreCase);

    private LayoutCatalog()
    {
    }

    public IEnumerable<TableLayout> Tables => _tables.Values;

    /// <summary>The built-in 1.14d layouts, with the tables in <paramref name="customFile"/> (if any) replaced.</summary>
    public static LayoutCatalog Load(string? customFile = null)
    {
        LayoutCatalog catalog = new();
        Stream resource = typeof(LayoutCatalog).Assembly.GetManifestResourceStream(BuiltInResource)
            ?? throw new InvalidOperationException($"{BuiltInResource} is missing from the program");
        using (StreamReader reader = new(resource))
        {
            catalog.Add(reader, BuiltInResource);
        }
        if (customFile != null)
        {
            using StreamReader reader = new(customFile);
            catalog.Add(reader, Path.GetFileName(customFile));
        }
        return catalog;
    }

    public TableLayout? Find(string table) => _tables.GetValueOrDefault(table);

    // Line format: table, record size, column, type, offset, size, link; separated by tabs, header first.
    private void Add(TextReader reader, string source)
    {
        Dictionary<string, (int RecordSize, List<Column> Columns)> read = new(StringComparer.OrdinalIgnoreCase);
        reader.ReadLine();
        for (int lineNumber = 2; reader.ReadLine() is { } line; lineNumber++)
        {
            if (line.Length == 0)
            {
                continue;
            }
            string[] fields = line.Split('\t');
            if (fields.Length < 6 || !Enum.TryParse(fields[3], ignoreCase: true, out ColumnType type) ||
                !TryParseNumber(fields[1], out int recordSize) || !TryParseNumber(fields[4], out int offset) ||
                !TryParseNumber(fields[5], out int size))
            {
                throw new InvalidDataException($"{source}, line {lineNumber}: expected table, record, column, type, offset, size, link");
            }
            Column column = new(fields[2], type, offset, size, fields.Length > 6 ? fields[6] : "");
            if (!read.TryGetValue(fields[0], out (int RecordSize, List<Column> Columns) table))
            {
                read[fields[0]] = table = (recordSize, []);
            }
            if (recordSize != table.RecordSize || column.End > recordSize)
            {
                throw new InvalidDataException($"{source}, line {lineNumber}: {fields[0]} '{column.Name}' doesn't fit its record");
            }
            table.Columns.Add(column);
        }
        foreach ((string name, (int recordSize, List<Column> columns)) in read)
        {
            _tables[name] = new TableLayout(name, recordSize, columns);
        }
    }

    // Decimal, or hexadecimal with 0x. Never negative.
    private static bool TryParseNumber(string text, out int value)
    {
        bool parsed = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? int.TryParse(text.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value)
            : int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        return parsed && value >= 0;
    }
}
