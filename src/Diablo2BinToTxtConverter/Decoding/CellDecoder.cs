using System.Globalization;
using Diablo2BinToTxtConverter.Layouts;
using Diablo2BinToTxtConverter.Tables;

namespace Diablo2BinToTxtConverter.Decoding;

/// <summary>Turns one stored value back into the text of its .txt cell.</summary>
internal sealed class CellDecoder(ExcelFiles files, KeyLists keys, StringTables strings, Warnings warnings)
{
    private readonly SpecialColumns _special = new(keys);
    private readonly FormulaDecoder _formulas = new(keys);
    private readonly Dictionary<string, byte[]?> _codeFiles = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="column">The column to read.</param>
    /// <param name="record">The row's record.</param>
    /// <param name="signed">
    /// Whether a byte or word may be negative. The .bin doesn't tell -1 from 255; both compile to the same.
    /// </param>
    public string Decode(Column column, ReadOnlySpan<byte> record, bool signed)
    {
        switch (column.Type)
        {
            case ColumnType.Text:
                return BinTable.ReadText(record, column.Offset, column.Size);
            case ColumnType.Code or ColumnType.KeyCode:
                return BinTable.ReadCode(record, column.Offset);
            case ColumnType.Bit:
                return ((record[column.Offset + column.Size / 8] >> (column.Size % 8)) & 1).ToString(CultureInfo.InvariantCulture);
        }

        int width = column.Type.Width();
        if (width == 0)
        {
            return _special.Decode(column, record);
        }
        uint value = BinTable.ReadNumber(record, column.Offset, width);
        // All bits set stands for "nothing" where the value is a row number or a position.
        bool nothing = value == uint.MaxValue >> (32 - 8 * width);
        return column.Type switch
        {
            ColumnType.KeyNameWord or ColumnType.KeyNameDword => keys.Key(column.Link, value) ?? $"#{value}",
            ColumnType.LinkByte or ColumnType.LinkWord or ColumnType.LinkDword =>
                nothing ? "" : keys.Key(column.Link, value) ?? Number(value),
            ColumnType.StringId => StringKey((int)value),
            ColumnType.Formula => nothing ? "" : Formula(column.Link, value),
            ColumnType.Byte => Number(signed ? (sbyte)value : value),
            ColumnType.Word => Number(signed ? (short)value : value),
            _ => Number((int)value),
        };
    }

    private string StringKey(int number)
    {
        if (number is 0 or StringTables.Missing)
        {
            return "";
        }
        if (strings.Key(number) is { } key)
        {
            return key;
        }
        warnings.Add(strings.IsEmpty
            ? "the string tables are needed to name strings, writing their numbers instead (see --tbl)"
            : "some string numbers aren't in the string tables, writing the numbers (are they the right .tbl files?)");
        return Number(number);
    }

    private string Formula(string codeFile, uint position)
    {
        if (!_codeFiles.TryGetValue(codeFile, out byte[]? code))
        {
            _codeFiles[codeFile] = code = files.ReadBin(codeFile);
        }
        if (code == null)
        {
            warnings.Add($"{codeFile}.bin is needed for the formulas, writing \"@position\" instead");
            return $"@{position}";
        }
        if (position < code.Length && _formulas.Decode(code, (int)position, codeFile) is { } text)
        {
            return text;
        }
        warnings.Add($"{codeFile}.bin has formulas that can't be read, writing \"@position\" instead");
        return $"@{position}";
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
