using System.Buffers.Binary;
using System.Text;

namespace Diablo2BinToTxtConverter.Tables;

/// <summary>
/// The game's string tables (data\local\lng\&lt;language&gt;\*.tbl). A .txt names a string by its key, the
/// .bin stores its number: the entry's index in its .tbl plus that file's base number.
/// </summary>
internal sealed class StringTables
{
    /// <summary>The number the game stores for "no such string": an empty cell or an unknown key.</summary>
    public const int Missing = 0x1506;

    // The files with their base numbers, in the order the game searches them for a key.
    private static readonly (string File, int Base)[] Files =
        [("patchstring.tbl", 10000), ("expansionstring.tbl", 20000), ("string.tbl", 0)];

    // Sizes of the .tbl's header and of one entry of its hash table.
    private const int HeaderSize = 21;
    private const int NodeSize = 17;

    private readonly Dictionary<int, string> _keys = new();
    private readonly Dictionary<string, int> _numbers = new(StringComparer.OrdinalIgnoreCase);

    public bool IsEmpty => _keys.Count == 0;

    public string? Key(int number) => _keys.GetValueOrDefault(number);

    /// <summary>The number the game would store for this cell text.</summary>
    public int NumberOf(string key) => _numbers.GetValueOrDefault(key, Missing);

    public static StringTables Load(string folder)
    {
        StringTables tables = new();
        foreach ((string file, int baseNumber) in Files)
        {
            string? path = Directory.EnumerateFiles(folder)
                .FirstOrDefault(candidate => Path.GetFileName(candidate).Equals(file, StringComparison.OrdinalIgnoreCase));
            if (path != null)
            {
                tables.Add(File.ReadAllBytes(path), baseNumber);
            }
        }
        return tables;
    }

    /// <summary>
    /// Adds one .tbl. Header: checksum (2 bytes), number of entries (2), size of the hash table (4), ...
    /// It is followed by 2 bytes per entry and then the hash table, whose nodes hold the key's position.
    /// </summary>
    public void Add(byte[] tbl, int baseNumber)
    {
        if (tbl.Length < HeaderSize)
        {
            throw new InvalidDataException("a .tbl file is too short to be a string table");
        }
        int entries = BinaryPrimitives.ReadUInt16LittleEndian(tbl.AsSpan(2));
        int nodes = BinaryPrimitives.ReadInt32LittleEndian(tbl.AsSpan(4));
        int firstNode = HeaderSize + 2 * entries;
        for (int index = 0; index < nodes && firstNode + (index + 1) * NodeSize <= tbl.Length; index++)
        {
            // Node: used (1 byte), index (2), hash (4), key position (4), text position (4), text length (2).
            ReadOnlySpan<byte> node = tbl.AsSpan(firstNode + index * NodeSize, NodeSize);
            int keyPosition = BinaryPrimitives.ReadInt32LittleEndian(node[7..]);
            if (node[0] == 0 || keyPosition < 0 || keyPosition >= tbl.Length)
            {
                continue;
            }
            ReadOnlySpan<byte> text = tbl.AsSpan(keyPosition);
            int end = text.IndexOf((byte)0);
            string key = Encoding.Latin1.GetString(end < 0 ? text : text[..end]);
            int number = baseNumber + BinaryPrimitives.ReadUInt16LittleEndian(node[1..]);
            _keys.TryAdd(number, key);
            _numbers.TryAdd(key, number);
        }
    }
}
