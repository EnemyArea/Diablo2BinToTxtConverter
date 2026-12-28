using Diablo2BinToTxtConverter.Tables;

namespace Diablo2BinToTxtConverter.Tests;

public sealed class TableConverterTests : IDisposable
{
    private readonly TestFolder _folder = new();

    public TableConverterTests() => _folder.UseLayouts(
        "pets\t0x8\tname\tKeyNameWord\t0x0\t0\tpets:name",
        "pets\t0x8\tlevel\tByte\t0x2\t0\t",
        "pets\t0x8\ttame\tBit\t0x3\t1\t",
        "pets\t0x8\tfriend\tLinkWord\t0x4\t0\tpets:name",
        "pets\t0x8\tspeed\tWord\t0x6\t0\t");

    public void Dispose() => _folder.Dispose();

    private static byte[] Pet(ushort name, byte level, bool tame, ushort friend, short speed) =>
        [.. BitConverter.GetBytes(name), level, (byte)(tame ? 2 : 0), .. BitConverter.GetBytes(friend), .. BitConverter.GetBytes(speed)];

    private static string[] Lines(TxtTable table) => [.. table.Rows.Select(row => string.Join('|', row))];

    [Fact]
    public void KeepsWhatOnlyTheReferenceHas()
    {
        _folder.WriteTxt("pets",
            "name\t*comment\tfriend\tlevel\ttame\tspeed",
            "Wolf\thowls\tBear\t07\t1\t-1",
            "Expansion",
            "Bear\tgrowls\t*none\t\t\t5");
        _folder.WriteBin("pets", Pet(0, 7, true, 1, -1), Pet(1, 0, false, 0xffff, 5));

        // Equal values keep their spelling: 07, an empty 0, a commented-out link.
        Assert.Equal(["Wolf|howls|Bear|07|1|-1", "Expansion|||||", "Bear|growls|*none|||5"], Lines(_folder.Convert("pets")));
    }

    [Fact]
    public void TakesValuesFromTheBin()
    {
        _folder.WriteTxt("pets", "name\tlevel\ttame\tfriend\tspeed", "Wolf\t1\t1\tBear\t-4", "Bear\t1\t\t\t5");
        _folder.WriteBin("pets", Pet(0, 9, false, 0xffff, -8), Pet(1, 0, true, 0, 6));

        Assert.Equal(["Wolf|9|0||-8", "Bear|0|1|Wolf|6"], Lines(_folder.Convert("pets")));
    }

    [Fact]
    public void NamesNewRowsTheSameEverywhere()
    {
        _folder.WriteTxt("pets", "name\tlevel\ttame\tfriend\tspeed", "Wolf\t1\t0\t\t5");
        _folder.WriteBin("pets", Pet(0, 1, false, 1, 5), Pet(1, 2, false, 0, 5));

        Assert.Equal(["Wolf|1|0|my_pets_1|5", "my_pets_1|2||Wolf|5"], Lines(_folder.Convert("pets", newKeyPrefix: "my_")));
        Assert.Equal(["Wolf|1|0|1|5", "#1|2||Wolf|5"], Lines(_folder.Convert("pets")));
    }

    [Fact]
    public void WorksWithoutReference()
    {
        _folder.WriteBin("pets", Pet(0, 7, true, 0xffff, -1));

        TxtTable converted = _folder.Convert("pets", useReference: false);
        Assert.Equal(["name", "level", "tame", "friend", "speed"], converted.Header);
        Assert.Equal(["#0|7|1||65535"], Lines(converted));
    }

    [Fact]
    public void RejectsRecordsOfAnotherSize()
    {
        _folder.WriteBin("pets", new byte[9]);
        Assert.Throws<InvalidDataException>(() => _folder.Convert("pets"));
    }

    [Fact]
    public void RejectsLayoutPastTheRecord() =>
        Assert.Throws<InvalidDataException>(() => _folder.UseLayouts("pets\t0x4\tlevel\tDword\t0x2\t0\t"));
}
