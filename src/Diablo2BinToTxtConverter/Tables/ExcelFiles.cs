namespace Diablo2BinToTxtConverter.Tables;

/// <summary>
/// Finds the tables' files: the .bin in one folder, the .txt in the reference folder first and next to
/// the .bin second. Upper and lower case don't matter, on any system.
/// </summary>
internal sealed class ExcelFiles
{
    private readonly Dictionary<string, string> _paths = new(StringComparer.OrdinalIgnoreCase);

    public ExcelFiles(string binFolder, string? referenceFolder = null)
    {
        foreach (string path in Directory.EnumerateFiles(binFolder))
        {
            _paths[Path.GetFileName(path)] = path;
        }
        if (referenceFolder == null)
        {
            return;
        }
        foreach (string path in Directory.EnumerateFiles(referenceFolder))
        {
            if (path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            {
                _paths[Path.GetFileName(path)] = path;
            }
        }
    }

    public byte[]? ReadBin(string table) =>
        _paths.TryGetValue(table + ".bin", out string? path) ? File.ReadAllBytes(path) : null;

    public TxtTable? ReadTxt(string table) =>
        _paths.TryGetValue(table + ".txt", out string? path) ? TxtTable.Load(path) : null;

    /// <summary>The names of all .bin files, without the extension, in alphabetical order.</summary>
    public IEnumerable<string> BinNames() => _paths.Keys
        .Where(name => name.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
        .Select(name => Path.GetFileNameWithoutExtension(name).ToLowerInvariant())
        .Order(StringComparer.Ordinal);
}
