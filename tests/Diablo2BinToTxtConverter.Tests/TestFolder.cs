using Diablo2BinToTxtConverter.Decoding;
using Diablo2BinToTxtConverter.Layouts;
using Diablo2BinToTxtConverter.Tables;

namespace Diablo2BinToTxtConverter.Tests;

/// <summary>
/// A temporary folder with small, made-up tables. The game's own files can't be part of this repository;
/// use the program's verify command to check against those.
/// </summary>
internal sealed class TestFolder : IDisposable
{
    private readonly string _path = Directory.CreateTempSubdirectory("bin-to-txt-").FullName;

    public LayoutCatalog Layouts { get; private set; } = LayoutCatalog.Load();

    public void Dispose() => Directory.Delete(_path, recursive: true);

    /// <summary>Writes a .txt; the first line is the header.</summary>
    public void WriteTxt(string table, params string[] lines) =>
        File.WriteAllText(Path.Combine(_path, table + ".txt"), string.Concat(lines.Select(line => line + "\r\n")));

    /// <summary>Writes a .bin from its records.</summary>
    public void WriteBin(string table, params byte[][] records) =>
        File.WriteAllBytes(Path.Combine(_path, table + ".bin"), [.. BitConverter.GetBytes(records.Length), .. records.SelectMany(record => record)]);

    /// <summary>Uses these layouts on top of the built-in ones.</summary>
    public void UseLayouts(params string[] lines)
    {
        string file = Path.Combine(_path, "layouts.tsv");
        File.WriteAllLines(file, lines.Prepend("table\trecord\tcolumn\ttype\toffset\tsize\tlink"));
        Layouts = LayoutCatalog.Load(file);
    }

    public KeyLists MakeKeys(string? newKeyPrefix = null) =>
        new(new ExcelFiles(_path), Layouts, new Warnings(TextWriter.Null), newKeyPrefix);

    public TxtTable Convert(string table, bool useReference = true, string? newKeyPrefix = null)
    {
        ExcelFiles files = new(_path);
        TableConverter converter = new(files, Layouts, new StringTables(), new Warnings(TextWriter.Null), newKeyPrefix);
        return converter.Convert(converter.Open(table), useReference ? files.ReadTxt(table) : null);
    }
}
