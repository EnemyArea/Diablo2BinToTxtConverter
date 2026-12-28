using System.Text;

namespace Diablo2BinToTxtConverter.Tables;

/// <summary>A tab-separated .txt table, read and written the way the game does it.</summary>
internal sealed class TxtTable(IReadOnlyList<string> header, IReadOnlyList<string[]> rows)
{
    public IReadOnlyList<string> Header { get; } = header;
    public IReadOnlyList<string[]> Rows { get; } = rows;

    public static TxtTable Load(string path) => Parse(File.ReadAllText(path, Encoding.Latin1));

    /// <summary>
    /// One row per line, the first one is the header. Empty lines are rows too, but a last line that
    /// doesn't end in a line break is ignored: the game counts line breaks.
    /// </summary>
    public static TxtTable Parse(string text)
    {
        string[] lines = text.Split('\n');
        // Split leaves whatever follows the last line break as one more line; it isn't a row.
        List<string[]> cells = lines.Take(Math.Max(1, lines.Length - 1)).Select(line => line.TrimEnd('\r').Split('\t')).ToList();
        return new TxtTable(cells[0], cells.Skip(1).ToList());
    }

    public void Save(string path)
    {
        StringBuilder text = new();
        foreach (IReadOnlyList<string> cells in Rows.Prepend(Header))
        {
            text.AppendJoin('\t', cells).Append("\r\n");
        }
        File.WriteAllText(path, text.ToString(), Encoding.Latin1);
    }

    /// <summary>The index of the first column of that name (case doesn't matter), or -1.</summary>
    public int IndexOf(string column)
    {
        for (int index = 0; index < Header.Count; index++)
        {
            if (Header[index].Equals(column, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }
        return -1;
    }

    /// <summary>A cell's text; empty when the row is shorter than the header.</summary>
    public string Cell(int row, int column) => column < Rows[row].Length ? Rows[row][column] : "";

    /// <summary>
    /// The line that only says "Expansion" separates classic from expansion content. The game skips it,
    /// so it has no record in the .bin.
    /// </summary>
    public bool IsSeparator(int row) => Cell(row, 0) == "Expansion";

    /// <summary>The rows that have a record in the .bin, in its order.</summary>
    public IEnumerable<int> CompiledRows() => Enumerable.Range(0, Rows.Count).Where(row => !IsSeparator(row));
}
