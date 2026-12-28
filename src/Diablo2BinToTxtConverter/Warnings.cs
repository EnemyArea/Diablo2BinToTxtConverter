namespace Diablo2BinToTxtConverter;

/// <summary>Prints each warning once, however many cells it concerns.</summary>
internal sealed class Warnings(TextWriter output)
{
    private readonly HashSet<string> _shown = [];

    public void Add(string message)
    {
        if (_shown.Add(message))
        {
            output.WriteLine($"warning: {message}");
        }
    }
}
