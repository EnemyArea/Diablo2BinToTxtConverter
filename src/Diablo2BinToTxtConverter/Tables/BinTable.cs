using System.Buffers.Binary;
using System.Text;
using Diablo2BinToTxtConverter.Layouts;

namespace Diablo2BinToTxtConverter.Tables;

/// <summary>
/// A compiled table (.bin): the number of rows as a 32-bit number, then one record of fixed size per row.
/// There is no header and there are no column names; the <see cref="TableLayout"/> supplies them.
/// </summary>
internal sealed class BinTable
{
    private const int HeaderSize = 4;

    private readonly byte[] _bytes;

    public BinTable(byte[] bytes, TableLayout layout)
    {
        (int rowCount, int? recordSize) = Measure(bytes);
        // A table without rows has no record to measure.
        bool empty = rowCount == 0 && bytes.Length == HeaderSize;
        if (!empty && recordSize != layout.RecordSize)
        {
            string found = recordSize is { } size ? $"{size} bytes" : "no whole number of bytes";
            throw new InvalidDataException(
                $"{layout.Name}.bin has {rowCount} rows of {found} each, the layout expects {layout.RecordSize} (a different game version, or a mod with its own layout: see --layouts)");
        }
        _bytes = bytes;
        Layout = layout;
        RowCount = rowCount;
    }

    public TableLayout Layout { get; }
    public int RowCount { get; }

    /// <summary>The row count a .bin states, and the record size that follows from its length (null: it doesn't divide evenly).</summary>
    public static (int RowCount, int? RecordSize) Measure(byte[] bytes)
    {
        if (bytes.Length < HeaderSize)
        {
            return (0, null);
        }
        int rowCount = BinaryPrimitives.ReadInt32LittleEndian(bytes);
        int body = bytes.Length - HeaderSize;
        return rowCount > 0 && body % rowCount == 0 ? (rowCount, body / rowCount) : (rowCount, null);
    }

    public ReadOnlySpan<byte> Record(int row) => _bytes.AsSpan(HeaderSize + row * Layout.RecordSize, Layout.RecordSize);

    /// <summary>An unsigned little-endian number of 1, 2 or 4 bytes.</summary>
    public static uint ReadNumber(ReadOnlySpan<byte> record, int offset, int width) => width switch
    {
        1 => record[offset],
        2 => BinaryPrimitives.ReadUInt16LittleEndian(record[offset..]),
        4 => BinaryPrimitives.ReadUInt32LittleEndian(record[offset..]),
        _ => throw new ArgumentOutOfRangeException(nameof(width)),
    };

    /// <summary>A text of at most <paramref name="size"/> characters, up to its NUL.</summary>
    public static string ReadText(ReadOnlySpan<byte> record, int offset, int size)
    {
        ReadOnlySpan<byte> text = record.Slice(offset, size);
        int end = text.IndexOf((byte)0);
        return Encoding.Latin1.GetString(end < 0 ? text : text[..end]);
    }

    /// <summary>A four-character code without its padding.</summary>
    public static string ReadCode(ReadOnlySpan<byte> record, int offset) =>
        Encoding.Latin1.GetString(record.Slice(offset, 4)).TrimEnd(' ', '\0');
}
