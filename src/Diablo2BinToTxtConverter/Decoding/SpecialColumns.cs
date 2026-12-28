using System.Text;
using Diablo2BinToTxtConverter.Layouts;
using static Diablo2BinToTxtConverter.Tables.BinTable;

namespace Diablo2BinToTxtConverter.Decoding;

/// <summary>
/// The few columns whose text game.exe takes apart with code written just for them. Their
/// <see cref="Column.Offset"/> is an index among the columns of the same type, not a position.
/// </summary>
internal sealed class SpecialColumns(KeyLists keys)
{
    private const int SetQuality = 5;

    // Item qualities as CubeMain.txt writes them, by number.
    private static readonly string[] Qualities = ["", "low", "nor", "hiq", "mag", "set", "rar", "uni", "crf", "tmp"];

    // Flags of a cube input and output that are a word of their own in the .txt.
    private static readonly (uint Flag, string Word)[] InputWords =
    [
        (0x004, "nos"), (0x008, "sock"), (0x010, "eth"), (0x020, "noe"), (0x080, "upg"),
        (0x100, "bas"), (0x200, "exc"), (0x400, "eli"), (0x800, "nru"),
    ];

    private static readonly (uint Flag, string Word)[] OutputWords =
    [
        (0x004, "eth"), (0x001, "mod"), (0x010, "uns"), (0x020, "rem"),
        (0x080, "exc"), (0x100, "eli"), (0x200, "rep"), (0x400, "rch"),
    ];

    public string Decode(Column column, ReadOnlySpan<byte> record) => column.Type switch
    {
        ColumnType.MonsterSkillMode => MonsterSkillMode(record, column.Offset),
        ColumnType.MonsterComponents => MonsterComponents(record, column.Offset),
        ColumnType.PresetPlace => PresetPlace(record),
        ColumnType.CubeInput => CubeInput(record.Slice(0x14 + 8 * column.Offset, 8)),
        ColumnType.CubeOutput => CubeOutput(record.Slice(0x4c + 0x54 * column.Offset, 0x54)),
        _ => throw new ArgumentException($"{column.Type} is not a special column"),
    };

    private string Key(string link, uint row) => keys.Key(link, row) ?? "";

    // MonStats Sk<n>mode: an animation mode, or for mode 14 ("sequence") the name of the sequence.
    private string MonsterSkillMode(ReadOnlySpan<byte> record, int index)
    {
        const uint sequenceMode = 14;
        bool hasSkill = (short)ReadNumber(record, 0x170 + 2 * index, 2) >= 0;
        if (!hasSkill)
        {
            return "";
        }
        uint mode = ReadNumber(record, 0x180 + index, 1);
        return mode == sequenceMode
            ? Key("monseq:sequence", ReadNumber(record, 0x188 + 2 * index, 2))
            : Key("monmode:code", mode);
    }

    // MonStats2 HDv, TRv, ...: a count and up to 12 component codes, separated by commas in the .txt.
    private string MonsterComponents(ReadOnlySpan<byte> record, int index)
    {
        uint count = Math.Min(12, ReadNumber(record, 0x15 + index, 1));
        List<string> codes = [];
        for (int component = 0; component < count; component++)
        {
            codes.Add(Key("compcode:code", ReadNumber(record, 0x26 + 12 * index + component, 1)));
        }
        return string.Join(',', codes);
    }

    // MonPreset Place: a byte that says which table, then the row in it.
    private string PresetPlace(ReadOnlySpan<byte> record)
    {
        string link = ReadNumber(record, 1, 1) switch
        {
            2 => "superuniques:Superunique",
            1 => "monstats:Id",
            _ => "monplace:code",
        };
        return Key(link, ReadNumber(record, 2, 2));
    }

    // CubeMain input 1..7, e.g. "hpot,qty=3" or "weap,mag,sock".
    // Words: flags, item or item type row, row + 1 of a unique or set item; bytes: quality, quantity.
    private string CubeInput(ReadOnlySpan<byte> input)
    {
        const uint isType = 0x02, isNamedItem = 0x40, anyItem = 0xffff;
        uint flags = ReadNumber(input, 0, 2), item = ReadNumber(input, 2, 2), namedItem = ReadNumber(input, 4, 2);
        uint quality = ReadNumber(input, 6, 1), quantity = ReadNumber(input, 7, 1);
        if (flags == 0)
        {
            return "";
        }

        bool named = (flags & isNamedItem) != 0;
        StringBuilder text = new();
        if (named)
        {
            text.Append(Key(quality == SetQuality ? "setitems:index" : "uniqueitems:index", namedItem - 1));
        }
        else if ((flags & isType) != 0)
        {
            text.Append(Key("itemtypes:code", item));
        }
        else
        {
            text.Append(item == anyItem ? "any" : Key("items:code", item));
        }
        if (quantity != 0)
        {
            text.Append($",qty={quantity}");
        }
        if (!named)
        {
            AppendQuality(text, quality);
        }
        AppendWords(text, flags, InputWords);
        return text.ToString();
    }

    // CubeMain output, e.g. "useitem,mod,reg". Laid out like an input, plus a byte for the kind of output
    // and three prefixes and suffixes for magic items. Its levels and mods are columns of their own.
    private string CubeOutput(ReadOnlySpan<byte> output)
    {
        const uint hasSockets = 0x02, isNamedItem = 0x08, reroll = 0x40;
        uint flags = ReadNumber(output, 0, 2), item = ReadNumber(output, 2, 2), namedItem = ReadNumber(output, 4, 2);
        uint quality = ReadNumber(output, 6, 1), quantity = ReadNumber(output, 7, 1), kind = ReadNumber(output, 8, 1);
        bool named = (flags & isNamedItem) != 0;
        StringBuilder text = new();
        switch (kind)
        {
            case 0x01:
                return "Cow Portal";
            case 0x02:
                return "Pandemonium Portal";
            case 0x03:
                return "Pandemonium Finale Portal";
            case 0xfc when named && quality == SetQuality:
                return Key("setitems:index", namedItem - 1); // the game reads nothing after a set item's name
            case 0xfc:
                text.Append(named ? Key("uniqueitems:index", namedItem - 1) : Key("items:code", item));
                break;
            case 0xfd:
                text.Append(Key("itemtypes:code", item));
                break;
            case 0xfe:
                text.Append("useitem");
                break;
            case 0xff:
                text.Append("usetype");
                break;
            default:
                return "";
        }

        // One byte holds either the quantity or the number of sockets.
        bool sockets = (flags & hasSockets) != 0;
        if (quantity != 0 && !sockets)
        {
            text.Append($",qty={quantity}");
        }
        AppendAffixes(text, output, 0x0c, "pre");
        AppendAffixes(text, output, 0x12, "suf");
        if (!named)
        {
            AppendQuality(text, quality);
        }
        if (sockets)
        {
            text.Append($",sock={quantity}");
        }
        if ((flags & reroll) != 0)
        {
            text.Append(",reg");
        }
        AppendWords(text, flags, OutputWords);
        return text.ToString();
    }

    private static void AppendQuality(StringBuilder text, uint quality)
    {
        if (quality > 0 && quality < Qualities.Length)
        {
            text.Append(',').Append(Qualities[quality]);
        }
    }

    private static void AppendAffixes(StringBuilder text, ReadOnlySpan<byte> output, int offset, string word)
    {
        for (int index = 0; index < 3; index++)
        {
            if (ReadNumber(output, offset + 2 * index, 2) is var affix and not 0)
            {
                text.Append($",{word}={affix}");
            }
        }
    }

    private static void AppendWords(StringBuilder text, uint flags, (uint Flag, string Word)[] words)
    {
        foreach ((uint flag, string word) in words)
        {
            if ((flags & flag) != 0)
            {
                text.Append(',').Append(word);
            }
        }
    }
}
