using Diablo2BinToTxtConverter.Decoding;
using Diablo2BinToTxtConverter.Layouts;
using Diablo2BinToTxtConverter.Tables;

namespace Diablo2BinToTxtConverter;

/// <summary>
/// Converts whole tables. Every value comes from the .bin. If there is a reference .txt, it supplies what
/// a .bin doesn't contain: the order of the columns, comment columns, "Expansion" lines and row names.
/// </summary>
internal sealed class TableConverter
{
    private readonly ExcelFiles _files;
    private readonly LayoutCatalog _layouts;
    private readonly CellDecoder _decoder;
    private readonly ReferenceSpelling _spelling;

    public TableConverter(ExcelFiles files, LayoutCatalog layouts, StringTables strings, Warnings warnings, string? newKeyPrefix = null)
    {
        _files = files;
        _layouts = layouts;
        KeyLists keys = new(files, layouts, warnings, newKeyPrefix);
        _decoder = new CellDecoder(files, keys, strings, warnings);
        _spelling = new ReferenceSpelling(keys, strings);
    }

    /// <summary>
    /// Opens a table's .bin. Usually that's one file, but Levels.txt is compiled into two of them,
    /// levels.bin and leveldefs.bin, row by row.
    /// </summary>
    public IReadOnlyList<BinTable> Open(string table)
    {
        TableLayout layout = _layouts.Find(table) ?? throw new InvalidDataException($"there is no layout for '{table}'");
        byte[] bytes = _files.ReadBin(table) ?? throw new FileNotFoundException($"{table}.bin not found");
        List<BinTable> parts = [new BinTable(bytes, layout)];
        if (layout.Name.Equals("levels", StringComparison.OrdinalIgnoreCase) &&
            _layouts.Find("leveldefs") is { } definitions && _files.ReadBin("leveldefs") is { } definitionBytes)
        {
            BinTable second = new(definitionBytes, definitions);
            if (second.RowCount != parts[0].RowCount)
            {
                throw new InvalidDataException("levels.bin and leveldefs.bin have different numbers of rows, they don't belong together");
            }
            parts.Add(second);
        }
        return parts;
    }

    /// <summary>Converts an opened table, over <paramref name="reference"/> if there is one.</summary>
    public TxtTable Convert(IReadOnlyList<BinTable> parts, TxtTable? reference)
    {
        List<string> header = [.. reference?.Header ?? []];
        // Whatever the reference doesn't have goes at the end, so nothing in the .bin gets lost.
        foreach (Column column in parts.SelectMany(part => part.Layout.Columns))
        {
            if (!header.Contains(column.Name, StringComparer.OrdinalIgnoreCase))
            {
                header.Add(column.Name);
            }
        }
        Source?[] sources = FindSources(parts, header, reference);

        List<string[]> rows = [];
        int rowCount = parts[0].RowCount;
        int binRow = 0;
        for (int row = 0; row < (reference?.Rows.Count ?? 0); row++)
        {
            if (reference!.IsSeparator(row))
            {
                rows.Add([.. header.Select((_, index) => reference.Cell(row, index))]);
            }
            else if (binRow < rowCount) // the reference's surplus rows aren't in the game's table
            {
                rows.Add(ConvertRow(sources, binRow++, index => reference.Cell(row, index)));
            }
        }
        // Rows the reference doesn't have, written in its style: a 0 stays an empty cell.
        Func<int, string>? emptyCell = reference == null ? null : _ => "";
        while (binRow < rowCount)
        {
            rows.Add(ConvertRow(sources, binRow++, emptyCell));
        }
        return new TxtTable(header, rows);
    }

    private string[] ConvertRow(Source?[] sources, int binRow, Func<int, string>? referenceCell)
    {
        string[] cells = new string[sources.Length];
        for (int index = 0; index < cells.Length; index++)
        {
            string? reference = referenceCell?.Invoke(index);
            if (sources[index] is not { } source)
            {
                cells[index] = reference ?? ""; // a comment, or a column the game doesn't read
                continue;
            }
            string decoded = _decoder.Decode(source.Column, source.Part.Record(binRow), source.Signed);
            cells[index] = reference == null ? decoded : _spelling.Choose(source.Column, decoded, reference);
        }
        return cells;
    }

    // Finds the stored column for each header cell. Where a name occurs twice (Armor.txt's mindam), the
    // game only fills the first one.
    private static Source?[] FindSources(IReadOnlyList<BinTable> parts, List<string> header, TxtTable? reference)
    {
        Source?[] sources = new Source?[header.Count];
        HashSet<string> taken = new(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < header.Count; index++)
        {
            string name = header[index];
            foreach (BinTable part in parts)
            {
                if (part.Layout.Find(name) is { } column && taken.Add(name))
                {
                    bool signed = reference != null && reference.CompiledRows().Any(row => reference.Cell(row, index).StartsWith('-'));
                    sources[index] = new Source(part, column, signed);
                }
            }
        }
        return sources;
    }

    /// <summary>Where a .txt column comes from; Signed if the reference has negative numbers in it.</summary>
    private sealed record Source(BinTable Part, Column Column, bool Signed);
}
