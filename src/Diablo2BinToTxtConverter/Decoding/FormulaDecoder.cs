using System.Buffers.Binary;
using System.Globalization;

namespace Diablo2BinToTxtConverter.Decoding;

/// <summary>
/// Turns a compiled formula ("calc") back into text, e.g. "ln34*(100+skill('Blizzard'.blvl)*par7)/100".
/// <para>
/// The game compiles formulas to bytecode for a small stack machine and keeps them in files of their own
/// (skillscode.bin, skilldesccode.bin, misscode.bin, itemscode.bin). Each step either puts a value on the
/// stack or takes some off and puts the result back. Doing the same with pieces of text instead of
/// numbers rebuilds the formula. docs/bin-format.md lists the opcodes.
/// </para>
/// </summary>
internal sealed class FormulaDecoder(KeyLists keys)
{
    // How tightly a piece of text holds together; the weaker ones need brackets inside the stronger ones.
    private const int Comparison = 1, Sum = 2, Product = 3, Power = 4, Negation = 5, Atom = 6;

    private const byte FunctionCall = 0x01, FirstOperator = 0x0a, Negate = 0x15, Conditional = 0x16;

    // Opcodes 0x0a to 0x14.
    private static readonly (string Text, int Strength)[] Operators =
    [
        ("<", Comparison), (">", Comparison), ("<=", Comparison), (">=", Comparison), ("==", Comparison), ("!=", Comparison),
        ("+", Sum), ("-", Sum), ("*", Product), ("/", Product), ("^", Power),
    ];

    private static readonly string[] SkillFunctions = ["min", "max", "rand", "skill", "miss", "stat", "sklvl"];
    private static readonly string[] ItemFunctions = ["min", "max", "rand", "stat"];

    /// <summary>A piece of the formula; Constant is set when it is just a number.</summary>
    private readonly record struct Piece(string Text, int Strength, int? Constant = null);

    /// <summary>
    /// The formula that starts at <paramref name="start"/> in the code file <paramref name="codeFile"/>
    /// ("skillscode"), or null when the bytecode makes no sense.
    /// </summary>
    public string? Decode(byte[] code, int start, string codeFile)
    {
        bool isItem = codeFile == "itemscode";
        string operandTable = codeFile == "misscode" ? "misscalc:code" : "skillcalc:code";
        Stack<Piece> stack = new();
        int position = start;
        while (position < code.Length)
        {
            byte opcode = code[position++];
            // The value that follows some opcodes, in bytes.
            int valueSize = opcode switch { FunctionCall or 4 or 7 => 1, 5 or 8 => 2, 6 or 9 => 4, _ => 0 };
            if (position + valueSize > code.Length)
            {
                return null;
            }
            ReadOnlySpan<byte> value = code.AsSpan(position, valueSize);
            position += valueSize;

            bool valid = true;
            switch (opcode)
            {
                case FunctionCall:
                    valid = Call(isItem ? ItemFunctions : SkillFunctions, value[0], isItem, stack);
                    break;
                case 4 or 5 or 6: // a named value ("lvl", "par1"), by its row in the operand table
                    int operand = opcode switch
                    {
                        4 => value[0],
                        5 => BinaryPrimitives.ReadInt16LittleEndian(value),
                        _ => BinaryPrimitives.ReadInt32LittleEndian(value),
                    };
                    // Items have no named values; the game's item compiler stores 0 for them.
                    stack.Push(new Piece(isItem ? "0" : NameOr(operandTable, operand, Number(operand)), Atom));
                    break;
                case 7 or 8 or 9: // a constant
                    int constant = opcode switch
                    {
                        7 => (sbyte)value[0],
                        8 => BinaryPrimitives.ReadInt16LittleEndian(value),
                        _ => BinaryPrimitives.ReadInt32LittleEndian(value),
                    };
                    stack.Push(new Piece(constant < 0 ? $"({Number(constant)})" : Number(constant), Atom, constant));
                    break;
                case >= FirstOperator and <= Conditional:
                    valid = Operate(opcode, stack);
                    break;
                default: // 0, 2, 3: the end
                    position = code.Length;
                    break;
            }
            if (!valid)
            {
                return null;
            }
        }
        return stack.Count switch
        {
            0 => "",
            1 => stack.Pop().Text,
            _ => null,
        };
    }

    private static bool Operate(byte opcode, Stack<Piece> stack)
    {
        int operandCount = opcode switch { Negate => 1, Conditional => 3, _ => 2 };
        if (stack.Count < operandCount)
        {
            return false;
        }
        Piece last = stack.Pop();
        switch (opcode)
        {
            case Negate:
                stack.Push(new Piece("-" + Bracket(last, Atom), Negation));
                break;
            case Conditional:
                // The game reads what surrounds a "?" in unexpected ways, so everything is bracketed.
                Piece then = stack.Pop(), condition = stack.Pop();
                stack.Push(new Piece($"({Bracket(condition, Atom)}?{Bracket(then, Atom)}:{Bracket(last, Atom)})", Atom));
                break;
            default:
                Piece first = stack.Pop();
                (string text, int strength) = Operators[opcode - FirstOperator];
                // Read from left to right: a-b-c is (a-b)-c, so only the right side needs brackets at equal
                // strength. Comparisons and powers get them on both sides to be safe.
                int leftStrength = strength switch { Comparison => Sum, Power => Atom, _ => strength };
                stack.Push(new Piece(Bracket(first, leftStrength) + text + Bracket(last, strength + 1), strength));
                break;
        }
        return true;
    }

    private bool Call(string[] functions, byte index, bool isItem, Stack<Piece> stack)
    {
        string name = index < functions.Length ? functions[index] : "";
        int argumentCount = name == "sklvl" ? 3 : 2;
        if (name == "" || stack.Count < argumentCount)
        {
            return false;
        }
        Piece[] arguments = new Piece[argumentCount];
        for (int argument = argumentCount - 1; argument >= 0; argument--)
        {
            arguments[argument] = stack.Pop();
        }
        (Piece first, Piece second) = (arguments[0], arguments[1]);
        // For the functions that look something up, the first argument is a row and the others say what to read.
        string text = name switch
        {
            "skill" => $"skill({RowName(first, "skills:skill")}.{ValueName(second, "skillcalc:code")})",
            "sklvl" => $"sklvl({RowName(first, "skills:skill")}.{ValueName(second, "skillcalc:code")}.{ValueName(arguments[2], "skillcalc:code")})",
            "miss" => $"miss({RowName(first, "missiles:Missile")}.{ValueName(second, "misscalc:code")})",
            "stat" => $"stat({RowName(first, "itemstatcost:stat")}.{StatValue(second, isItem)})",
            _ => $"{name}({first.Text},{second.Text})",
        };
        stack.Push(new Piece(text, Atom));
        return true;
    }

    private string RowName(Piece piece, string link) =>
        piece.Constant is { } row && keys.Key(link, row) is { Length: > 0 } key ? $"'{key}'" : piece.Text;

    private string ValueName(Piece piece, string link) =>
        piece.Constant is { } row ? NameOr(link, row, piece.Text) : piece.Text;

    private string NameOr(string link, int row, string otherwise) =>
        keys.Key(link, row) is { Length: > 0 } name ? name : otherwise;

    // Which value of a stat: the item compiler numbers them differently.
    private static string StatValue(Piece piece, bool isItem) => piece.Constant switch
    {
        1 => isItem ? "accr" : "base",
        2 => "mod",
        _ => isItem ? "base" : "accr",
    };

    private static string Bracket(Piece piece, int neededStrength) =>
        piece.Strength >= neededStrength ? piece.Text : $"({piece.Text})";

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}
