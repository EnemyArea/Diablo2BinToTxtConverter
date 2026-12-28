using System.Globalization;
using Diablo2BinToTxtConverter.Layouts;
using Diablo2BinToTxtConverter.Tables;

namespace Diablo2BinToTxtConverter.Decoding;

/// <summary>
/// Many different texts compile to the same value: "", "0" and "00"; "a + b" and "a+b"; "Skeleton" and
/// "skeleton". When the reference .txt has such a cell, its text is kept, so that comparing the result with
/// the reference shows real changes only.
/// </summary>
internal sealed class ReferenceSpelling(KeyLists keys, StringTables strings)
{
    // Where the game looks up the text of a Parameter column, in this order.
    private static readonly string[] ParameterLinks = ["skills:skill", "montype:type", "states:state"];

    /// <summary>The reference's text if it means the same as the decoded one, otherwise the decoded one.</summary>
    public string Choose(Column column, string decoded, string reference) =>
        decoded == reference || MeansTheSame(column, decoded, reference) ? reference : decoded;

    private bool MeansTheSame(Column column, string decoded, string reference)
    {
        switch (column.Type)
        {
            case ColumnType.Byte or ColumnType.Word or ColumnType.Dword:
                return SameNumber(decoded, reference, 8 * column.Type.Width());
            case ColumnType.Bit:
                return TryNumber(reference, out long flag) && (flag != 0) == (decoded == "1");
            case ColumnType.Parameter:
                return SameNumber(decoded, reference, 32) || SameParameter(decoded, reference);
            case ColumnType.StringId:
                // An empty cell and a key that doesn't exist are both stored as "no string".
                return decoded == "" ? !strings.IsEmpty && strings.NumberOf(reference) == StringTables.Missing
                    : decoded.Equals(reference, StringComparison.OrdinalIgnoreCase);
            case ColumnType.Formula:
                return Compact(decoded) == Compact(reference);
            case ColumnType.CubeInput or ColumnType.CubeOutput: // the words after the item can be in any order
                return Words(decoded).Order(StringComparer.Ordinal).SequenceEqual(Words(reference).Order(StringComparer.Ordinal));
            case ColumnType.MonsterComponents:
                return Words(decoded).SequenceEqual(Words(reference));
            case ColumnType.Text:
                return false;
            default: // codes, keys and links
                // An empty link cell and one with an unknown key (a comment such as "*enr") are the same.
                return decoded.Equals(reference.Trim(), StringComparison.OrdinalIgnoreCase) ||
                    (column.Type.IsLink() && decoded == "" && keys.IsKnown(column.Link) && keys.RowOf(column.Link, reference) == null);
        }
    }

    private bool SameParameter(string decoded, string reference)
    {
        int? row = ParameterLinks.Select(link => keys.RowOf(link, reference)).FirstOrDefault(found => found != null);
        return row?.ToString(CultureInfo.InvariantCulture) == decoded;
    }

    // The same bits once stored in the column: -1 and 255 are the same byte.
    private static bool SameNumber(string decoded, string reference, int bits)
    {
        long mask = (1L << bits) - 1;
        return TryNumber(decoded, out long first) && TryNumber(reference, out long second) && (first & mask) == (second & mask);
    }

    private static bool TryNumber(string text, out long value)
    {
        value = 0; // an empty cell is 0
        return text == "" || long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    // Spaces don't matter in a formula, and quotes are only what a spreadsheet puts around a comma.
    private static string Compact(string formula) =>
        string.Concat(formula.Where(character => character is not (' ' or '"'))).ToLowerInvariant();

    private static IEnumerable<string> Words(string list) =>
        list.Trim('"').ToLowerInvariant().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}
