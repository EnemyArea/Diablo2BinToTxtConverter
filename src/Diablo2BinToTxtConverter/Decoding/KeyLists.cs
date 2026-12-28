using Diablo2BinToTxtConverter.Layouts;
using Diablo2BinToTxtConverter.Tables;

namespace Diablo2BinToTxtConverter.Decoding;

/// <summary>
/// Turns row numbers back into the keys the .txt uses. A .bin refers to a row of another table by number;
/// "skills:skill" row 36 is Fire Bolt. The list of keys comes from the linked table: from its .bin when
/// that contains the key, otherwise from its .txt.
/// </summary>
internal sealed class KeyLists(ExcelFiles files, LayoutCatalog layouts, Warnings warnings, string? newKeyPrefix = null)
{
    // The game compares only this many characters of a name.
    private const int SignificantLength = 31;

    // Tables with named keys that have no layout, because their .bin holds nothing but numbers.
    private static readonly HashSet<string> NamedKeyTables =
        new(StringComparer.OrdinalIgnoreCase) { "events", "monai", "monplace", "sounds" };

    private readonly Dictionary<string, KeyList?> _lists = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _rowCounts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The key of a row, or null when it isn't known. <paramref name="link"/> is "table:key column".
    /// With a prefix for new keys, a row that the linked .bin has but the key list doesn't (added by a
    /// mod) gets a made-up name; the same one wherever it's used, so the references still work.
    /// </summary>
    public string? Key(string link, long row)
    {
        KeyList? list = List(link);
        if (list != null && row >= 0 && row < list.Keys.Count)
        {
            return list.Keys[(int)row];
        }
        string table = TableOf(link);
        if (newKeyPrefix != null && row >= 0 && row < RowCount(table))
        {
            return $"{newKeyPrefix}{table}_{row}";
        }
        if (list == null)
        {
            warnings.Add($"{table}.txt is needed to name its rows, writing row numbers instead (see --txt)");
        }
        return null;
    }

    /// <summary>The first row with that key, or null. Upper and lower case are the same.</summary>
    public int? RowOf(string link, string key) =>
        List(link) is { } list && list.Rows.TryGetValue(Significant(key), out int row) ? row : null;

    /// <summary>Whether the keys behind a link are known at all.</summary>
    public bool IsKnown(string link) => List(link) != null;

    private KeyList? List(string link)
    {
        if (!_lists.TryGetValue(link, out KeyList? list))
        {
            _lists[link] = list = Load(link) is { } keys ? new KeyList(keys) : null;
        }
        return list;
    }

    private List<string>? Load(string link)
    {
        switch (link)
        {
            case "list:range":
                return ["none", "h2h", "rng", "both", "loc"]; // Skills.txt's range: built into the game
            case "treasureclassex:Treasure Class":
                return TreasureClasses();
        }

        string table = TableOf(link);
        string keyColumn = link[(table.Length + 1)..];
        // An item's number counts through all three item tables.
        string[] tables = table == "items" ? ["weapons", "armor", "misc"] : [table];
        List<string> keys = [];
        foreach (string part in tables)
        {
            List<string>? partKeys = KeysFromBin(part, keyColumn) ?? KeysFromTxt(part, keyColumn);
            if (partKeys == null)
            {
                return null;
            }
            keys.AddRange(partKeys);
        }
        // A name that was there before doesn't get a number of its own. Codes aren't checked for that.
        bool named = NamedKeyTables.Contains(table) || (layouts.Find(table)?.Find(keyColumn)?.Type.IsNamedKey() ?? false);
        return named ? keys.DistinctBy(Significant, StringComparer.OrdinalIgnoreCase).ToList() : keys;
    }

    // The game puts its own treasure classes in front of the ones from the table: an unnamed one, then for
    // each item type with TreasureClass set the classes <code>3, <code>6 .. <code>96 ("armo3", "weap87").
    private List<string>? TreasureClasses()
    {
        List<string>? codes = KeysFromBin("itemtypes", "code") ?? KeysFromTxt("itemtypes", "code");
        List<string>? flags = NumbersFromBin("itemtypes", "treasureclass") ?? KeysFromTxt("itemtypes", "treasureclass");
        List<string>? classes = KeysFromBin("treasureclassex", "Treasure Class") ?? KeysFromTxt("treasureclassex", "Treasure Class");
        if (codes == null || flags == null || classes == null)
        {
            return null;
        }
        List<string> keys = [""];
        foreach ((string code, string flag) in codes.Zip(flags))
        {
            for (int level = 3; flag == "1" && level <= 96; level += 3)
            {
                keys.Add($"{code}{level}");
            }
        }
        keys.AddRange(classes);
        return keys;
    }

    private List<string>? KeysFromTxt(string table, string column)
    {
        TxtTable? txt = files.ReadTxt(table);
        int index = txt?.IndexOf(column) ?? -1;
        return index < 0 ? null : txt!.CompiledRows().Select(row => txt.Cell(row, index)).ToList();
    }

    private List<string>? KeysFromBin(string table, string column) =>
        layouts.Find(table)?.Find(column) switch
        {
            { Type: ColumnType.KeyCode } key => ReadColumn(table, record => BinTable.ReadCode(record, key.Offset)),
            { Type: ColumnType.Text } key => ReadColumn(table, record => BinTable.ReadText(record, key.Offset, key.Size)),
            _ => null, // a named key: the record only has its number
        };

    private List<string>? NumbersFromBin(string table, string column) =>
        layouts.Find(table)?.Find(column) is { } number && number.Type.IsNumber()
            ? ReadColumn(table, record => BinTable.ReadNumber(record, number.Offset, number.Type.Width()).ToString())
            : null;

    private delegate string RecordReader(ReadOnlySpan<byte> record);

    private List<string>? ReadColumn(string table, RecordReader read)
    {
        if (files.ReadBin(table) is not { } bytes || layouts.Find(table) is not { } layout)
        {
            return null;
        }
        BinTable bin = new(bytes, layout);
        List<string> cells = [];
        for (int row = 0; row < bin.RowCount; row++)
        {
            cells.Add(read(bin.Record(row)));
        }
        return cells;
    }

    private int RowCount(string table)
    {
        if (!_rowCounts.TryGetValue(table, out int count))
        {
            _rowCounts[table] = count = files.ReadBin(table) is { } bytes ? BinTable.Measure(bytes).RowCount : 0;
        }
        return count;
    }

    private static string TableOf(string link) => link[..link.IndexOf(':')];

    private static string Significant(string key) => key.Length > SignificantLength ? key[..SignificantLength] : key;

    /// <summary>Keys by row, and the first row of each key.</summary>
    private sealed class KeyList
    {
        public KeyList(List<string> keys)
        {
            Keys = keys;
            for (int row = 0; row < keys.Count; row++)
            {
                Rows.TryAdd(Significant(keys[row]), row);
            }
        }

        public List<string> Keys { get; }
        public Dictionary<string, int> Rows { get; } = new(StringComparer.OrdinalIgnoreCase);
    }
}
