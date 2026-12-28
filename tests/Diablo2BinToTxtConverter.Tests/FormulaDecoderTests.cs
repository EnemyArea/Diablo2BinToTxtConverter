using Diablo2BinToTxtConverter.Decoding;

namespace Diablo2BinToTxtConverter.Tests;

/// <summary>Bytecode in, formula text out. Opcodes: docs/bin-format.md.</summary>
public sealed class FormulaDecoderTests : IDisposable
{
    private readonly TestFolder _folder = new();
    private readonly FormulaDecoder _decoder;

    public FormulaDecoderTests()
    {
        _folder.WriteTxt("skillcalc", "code", "par1", "lvl");
        _folder.WriteTxt("skills", "skill", "Attack", "Fire Bolt");
        _decoder = new FormulaDecoder(_folder.MakeKeys());
    }

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("0704 0400 0a", "4<par1")]
    [InlineData("0401 0703 11 0400 12", "(lvl-3)*par1")] // the weaker "-" needs brackets
    [InlineData("0400 0401 12 0703 10", "par1*lvl+3")] // the stronger "*" doesn't
    [InlineData("0709 0703 0702 11 11", "9-(3-2)")]
    [InlineData("0709 0703 11 0702 11", "9-3-2")]
    [InlineData("0400 15", "-par1")]
    [InlineData("07ff", "(-1)")]
    [InlineData("08e803", "1000")]
    [InlineData("0401 0704 0a 0401 0702 16", "((lvl<4)?lvl:2)")]
    [InlineData("0705 0401 0100", "min(5,lvl)")]
    [InlineData("0701 0701 0103", "skill('Fire Bolt'.lvl)")]
    public void DecodesFormula(string bytecode, string expected)
    {
        byte[] code = Convert.FromHexString(bytecode.Replace(" ", "") + "00");
        Assert.Equal(expected, _decoder.Decode(code, 0, "skillscode"));
    }

    [Theory]
    [InlineData("0701 10")] // "+" with a single value
    [InlineData("0701 0702")] // two values left over
    [InlineData("0701 0702 0163")] // an unknown function
    [InlineData("09 01")] // cut off in the middle of a number
    public void RejectsBrokenBytecode(string bytecode)
    {
        byte[] code = Convert.FromHexString(bytecode.Replace(" ", ""));
        Assert.Null(_decoder.Decode(code, 0, "skillscode"));
    }
}
