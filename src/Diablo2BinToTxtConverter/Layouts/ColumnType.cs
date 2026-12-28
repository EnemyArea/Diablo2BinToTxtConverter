namespace Diablo2BinToTxtConverter.Layouts;

/// <summary>
/// How a column's value is stored in a record. docs/bin-format.md describes each type and lists the
/// numbers game.exe itself uses for them.
/// </summary>
internal enum ColumnType
{
    // Plain values.

    /// <summary>Text of at most Size characters, NUL-terminated when shorter.</summary>
    Text,
    /// <summary>A 32-bit number.</summary>
    Dword,
    /// <summary>A 16-bit number.</summary>
    Word,
    /// <summary>An 8-bit number.</summary>
    Byte,
    /// <summary>A yes/no flag: bit number Size, counted from the byte at Offset.</summary>
    Bit,
    /// <summary>A four-character code such as "hax", padded with spaces.</summary>
    Code,

    // The row's own key: what other tables use to refer to this row.

    /// <summary>The row's key, a four-character code. The only kind of key the record really contains.</summary>
    KeyCode,
    /// <summary>The row's key, a name. The record only has its number (16 bits), not the name.</summary>
    KeyNameWord,
    /// <summary>The row's key, a name. The record only has its number (32 bits), not the name.</summary>
    KeyNameDword,

    // References to a row of another table (Link says which), stored as that row's number.

    /// <summary>A row number of the linked table, 8 bits.</summary>
    LinkByte,
    /// <summary>A row number of the linked table, 16 bits.</summary>
    LinkWord,
    /// <summary>A row number of the linked table, 32 bits.</summary>
    LinkDword,

    // Values that need more than a lookup.

    /// <summary>The number of an entry in the game's string tables (.tbl), 16 bits.</summary>
    StringId,
    /// <summary>A formula: the position of its bytecode in the file named by Link (e.g. skillscode.bin).</summary>
    Formula,
    /// <summary>A property parameter: a number, or the row of the skill, monster type or state named there.</summary>
    Parameter,

    // Columns with a record structure of their own. Their Offset isn't a position but an index
    // among the columns of the same type (Sk1mode 0, Sk2mode 1, ...). See SpecialColumns.

    /// <summary>MonStats Sk1mode..Sk8mode: the animation a monster uses a skill with.</summary>
    MonsterSkillMode,
    /// <summary>MonStats2 HDv..S8v: the list of graphics a body part can have.</summary>
    MonsterComponents,
    /// <summary>MonPreset Place: a super unique, a monster or a placement rule.</summary>
    PresetPlace,
    /// <summary>CubeMain input 1..7.</summary>
    CubeInput,
    /// <summary>CubeMain output, output b, output c.</summary>
    CubeOutput,
}

internal static class ColumnTypes
{
    /// <summary>Bytes the stored number takes; 0 for types that aren't one plain number.</summary>
    public static int Width(this ColumnType type) => type switch
    {
        ColumnType.Dword or ColumnType.KeyNameDword or ColumnType.LinkDword or ColumnType.Formula or ColumnType.Parameter => 4,
        ColumnType.Word or ColumnType.KeyNameWord or ColumnType.LinkWord or ColumnType.StringId => 2,
        ColumnType.Byte or ColumnType.LinkByte => 1,
        _ => 0,
    };

    public static bool IsNumber(this ColumnType type) => type is ColumnType.Dword or ColumnType.Word or ColumnType.Byte;

    public static bool IsLink(this ColumnType type) => type is ColumnType.LinkByte or ColumnType.LinkWord or ColumnType.LinkDword;

    /// <summary>The row's key is a name, which the .bin doesn't contain.</summary>
    public static bool IsNamedKey(this ColumnType type) => type is ColumnType.KeyNameWord or ColumnType.KeyNameDword;
}
