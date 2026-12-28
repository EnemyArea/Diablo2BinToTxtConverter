namespace Diablo2BinToTxtConverter;

/// <summary>The command line after the command: one path and "--name value" pairs.</summary>
internal sealed class Options
{
    private readonly Dictionary<string, string> _values = new();

    public string? Path { get; private init; }

    public string? this[string name] => _values.GetValueOrDefault(name);

    /// <param name="args">The arguments.</param>
    /// <param name="known">The options this command has; any other one is an error.</param>
    public static Options Parse(IReadOnlyList<string> args, params string[] known)
    {
        string? path = null;
        Dictionary<string, string> values = new();
        for (int index = 0; index < args.Count; index++)
        {
            string argument = args[index];
            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                path = path == null ? argument : throw new ArgumentException($"unexpected argument '{argument}'");
                continue;
            }
            if (!known.Contains(argument))
            {
                throw new ArgumentException($"unknown option {argument}");
            }
            if (++index >= args.Count)
            {
                throw new ArgumentException($"{argument} needs a value");
            }
            values[argument] = args[index];
        }
        Options options = new() { Path = path };
        foreach ((string name, string value) in values)
        {
            options._values[name] = value;
        }
        return options;
    }
}
