using System.Text;
using Diablo2BinToTxtConverter.Layouts;
using Diablo2BinToTxtConverter.Tables;

namespace Diablo2BinToTxtConverter.Tests;

public sealed class FileFormatTests
{
    [Fact]
    public void TxtCountsLineBreaks()
    {
        TxtTable table = TxtTable.Parse("name\tvalue\r\na\t1\r\n\r\nExpansion\r\nb\r\nnot counted");
        Assert.Equal(["name", "value"], table.Header);
        Assert.Equal([0, 1, 3], table.CompiledRows()); // the empty line is a row, "Expansion" isn't
        Assert.Equal("", table.Cell(3, 1));
    }

    [Fact]
    public void BuiltInLayoutsLoad()
    {
        LayoutCatalog layouts = LayoutCatalog.Load();
        Assert.Equal(84, layouts.Tables.Count());
        Assert.Equal(0x23c, layouts.Find("Skills")!.RecordSize);
    }

    [Fact]
    public void StringTableNumbersStartAtTheFilesBase()
    {
        // Header (21 bytes), 2 bytes for the one entry, one 17-byte node, then the key.
        byte[] tbl = new byte[21 + 2 + 17];
        tbl[2] = 1; // entries
        tbl[4] = 1; // nodes
        tbl[23] = 1; // node: used
        tbl[24] = 7; // node: index
        tbl[30] = (byte)tbl.Length; // node: position of the key
        StringTables strings = new();
        strings.Add([.. tbl, .. Encoding.Latin1.GetBytes("Hello\0")], 10000);

        Assert.Equal("Hello", strings.Key(10007));
        Assert.Equal(10007, strings.NumberOf("hello"));
        Assert.Equal(StringTables.Missing, strings.NumberOf("nobody"));
    }
}
