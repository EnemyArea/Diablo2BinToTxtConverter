namespace Diablo2BinToTxtConverter.Layouts;

/// <summary>One column of a compiled table.</summary>
/// <param name="Name">The column's name in the .txt header.</param>
/// <param name="Type">How the value is stored.</param>
/// <param name="Offset">Position in the record, in bytes (an index for the special types, see <see cref="ColumnType"/>).</param>
/// <param name="Size">Length of a text, or the number of a bit; otherwise 0.</param>
/// <param name="Link">
/// What a stored row number refers to, as "table:key column" ("skills:skill"), or a formula's code file
/// ("skillscode"); otherwise empty.
/// </param>
internal sealed record Column(string Name, ColumnType Type, int Offset, int Size = 0, string Link = "")
{
    /// <summary>The first byte after everything this column reads; must not be past the record's end.</summary>
    public int End => Type switch
    {
        ColumnType.Text => Offset + Size,
        ColumnType.Bit => Offset + Size / 8 + 1,
        ColumnType.Code or ColumnType.KeyCode => Offset + 4,
        ColumnType.MonsterSkillMode => 0x188 + 2 * Offset + 2,
        ColumnType.MonsterComponents => 0x26 + 12 * Offset + 12,
        ColumnType.PresetPlace => 4,
        ColumnType.CubeInput => 0x14 + 8 * Offset + 8,
        ColumnType.CubeOutput => 0x4c + 0x54 * Offset + 0x54,
        _ => Offset + Type.Width(),
    };
}

/// <summary>The columns of one table and the size of its records.</summary>
internal sealed class TableLayout(string name, int recordSize, IReadOnlyList<Column> columns)
{
    private readonly Dictionary<string, Column> _byName = columns
        .GroupBy(column => column.Name, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

    public string Name { get; } = name;
    public int RecordSize { get; } = recordSize;
    public IReadOnlyList<Column> Columns { get; } = columns;

    /// <summary>The column of that name (upper and lower case are the same to the game), or null.</summary>
    public Column? Find(string column) => _byName.GetValueOrDefault(column);
}
