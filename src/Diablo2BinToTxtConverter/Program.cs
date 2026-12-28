using Diablo2BinToTxtConverter.Layouts;
using Diablo2BinToTxtConverter.Tables;

namespace Diablo2BinToTxtConverter;

/// <summary>The command line program.</summary>
internal static class Program
{
    private const int Success = 0, DifferencesFound = 1, Failure = 2;

    private const string Usage = """
        Converts Diablo II 1.14d compiled tables (data\global\excel\*.bin) back to .txt.

        convert <file.bin or folder> --out <folder> [options]
            Writes a .txt for the .bin, or for every .bin in the folder.
              --txt <folder>          Reference .txt files, e.g. the original game's. They supply column
                                      order, comments and the row names a .bin doesn't contain.
                                      Without it, .txt files next to the .bin are used.
              --tbl <folder>          The string tables (string.tbl, patchstring.tbl, expansionstring.tbl).
                                      Found automatically in an extracted data folder (data\local\lng\eng).
              --name-prefix <text>    Makes up names for rows the reference doesn't have:
                                      "my_" gives my_skills_357 instead of a number.
              --layouts <file.tsv>    Layouts for tables a mod has changed (see docs/bin-format.md).

        verify <folder> [--tbl <folder>] [--layouts <file.tsv>]
            Converts every .bin that has its .txt next to it and lists the cells that differ.

        info <file.bin> [--layouts <file.tsv>]
            Shows the row count, the record size and whether there is a matching layout.
        """;

    private static int Main(string[] args)
    {
        try
        {
            switch (args.FirstOrDefault())
            {
                case "convert":
                    return Convert(Options.Parse(args[1..], "--out", "--txt", "--tbl", "--name-prefix", "--layouts"));
                case "verify":
                    return Verify(Options.Parse(args[1..], "--tbl", "--layouts"));
                case "info":
                    return Info(Options.Parse(args[1..], "--layouts"));
                case null or "help" or "--help" or "-h":
                    Console.WriteLine(Usage);
                    return Success;
                default:
                    throw new ArgumentException($"unknown command '{args[0]}', see --help");
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return Failure;
        }
    }

    private static int Convert(Options options)
    {
        string path = PathOf(options);
        string outFolder = Path.GetFullPath(options["--out"] ?? throw new ArgumentException("--out <folder> is missing"));
        bool wholeFolder = Directory.Exists(path);
        string binFolder = wholeFolder ? path : Path.GetDirectoryName(path)!;
        // Writing there could overwrite the game's (or a mod's) own .txt files.
        foreach (string input in new[] { binFolder, options["--txt"] }.OfType<string>())
        {
            if (Path.TrimEndingDirectorySeparator(Path.GetFullPath(input)).Equals(Path.TrimEndingDirectorySeparator(outFolder), StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("--out must not be a folder the files are read from");
            }
        }

        LayoutCatalog layouts = LayoutCatalog.Load(options["--layouts"]);
        ExcelFiles files = new(binFolder, options["--txt"]);
        TableConverter converter = MakeConverter(files, layouts, binFolder, options);
        if (!wholeFolder)
        {
            ConvertTable(Path.GetFileNameWithoutExtension(path));
            return Success;
        }

        int written = 0;
        List<string> skipped = [];
        foreach (string table in files.BinNames().Where(name => name != "leveldefs")) // a part of levels
        {
            if (layouts.Find(table) == null)
            {
                skipped.Add(table);
                continue;
            }
            try
            {
                ConvertTable(table);
                written++;
            }
            catch (InvalidDataException exception)
            {
                Console.Error.WriteLine($"warning: {exception.Message}");
                skipped.Add(table);
            }
        }
        Console.WriteLine($"{written} tables written to {outFolder}");
        if (skipped.Count > 0)
        {
            Console.WriteLine($"not converted: {string.Join(", ", skipped)}");
        }
        return written > 0 ? Success : Failure;

        void ConvertTable(string table)
        {
            IReadOnlyList<BinTable> parts = converter.Open(table);
            TxtTable? reference = files.ReadTxt(table);
            TxtTable converted = converter.Convert(parts, reference);
            Directory.CreateDirectory(outFolder);
            converted.Save(Path.Combine(outFolder, table + ".txt"));

            int rows = parts[0].RowCount;
            string note = reference == null ? " (no reference .txt)"
                : reference.CompiledRows().Count() is var expected && expected != rows ? $" (the reference .txt has {expected})"
                : "";
            Console.WriteLine($"{table}: {rows} rows{note}");
        }
    }

    private static int Verify(Options options)
    {
        string folder = PathOf(options);
        LayoutCatalog layouts = LayoutCatalog.Load(options["--layouts"]);
        ExcelFiles files = new(folder);
        TableConverter converter = MakeConverter(files, layouts, folder, options);
        int tables = 0, identical = 0;
        foreach (string table in files.BinNames().Where(name => name != "leveldefs" && layouts.Find(name) != null))
        {
            if (files.ReadTxt(table) is not { } original)
            {
                continue;
            }
            IReadOnlyList<BinTable> parts = converter.Open(table);
            TxtTable converted = converter.Convert(parts, original);
            List<(string Column, string Txt, string Bin)> differences = [];
            for (int row = 0; row < Math.Min(original.Rows.Count, converted.Rows.Count); row++)
            {
                for (int column = 0; column < original.Header.Count; column++)
                {
                    if (original.Cell(row, column) != converted.Rows[row][column])
                    {
                        differences.Add((original.Header[column], original.Cell(row, column), converted.Rows[row][column]));
                    }
                }
            }
            int originalRows = original.CompiledRows().Count();
            tables++;
            if (differences.Count == 0 && originalRows == parts[0].RowCount)
            {
                identical++;
                continue;
            }
            Console.WriteLine($"{table}: {parts[0].RowCount} rows (.txt: {originalRows}), {differences.Count} cells differ");
            foreach (var group in differences.GroupBy(difference => difference).OrderByDescending(group => group.Count()))
            {
                Console.WriteLine($"    {group.Key.Column}: .txt '{group.Key.Txt}', .bin '{group.Key.Bin}'{(group.Count() > 1 ? $" ({group.Count()}x)" : "")}");
            }
        }
        Console.WriteLine($"{tables} tables compared, {identical} identical");
        return tables > 0 && tables == identical ? Success : DifferencesFound;
    }

    private static int Info(Options options)
    {
        string path = PathOf(options);
        (int rowCount, int? recordSize) = BinTable.Measure(File.ReadAllBytes(path));
        Console.WriteLine($"{Path.GetFileName(path)}: {rowCount} rows, {(recordSize is { } size ? $"{size} (0x{size:x}) bytes each" : "which don't divide the file evenly: not a table")}");
        TableLayout? layout = LayoutCatalog.Load(options["--layouts"]).Find(Path.GetFileNameWithoutExtension(path));
        Console.WriteLine(layout == null ? "no layout for this table"
            : layout.RecordSize == recordSize ? $"the layout matches, {layout.Columns.Count} columns"
            : $"the layout doesn't match, it expects {layout.RecordSize} (0x{layout.RecordSize:x}) bytes");
        return Success;
    }

    private static string PathOf(Options options) =>
        Path.GetFullPath(options.Path ?? throw new ArgumentException("no file or folder given"));

    private static TableConverter MakeConverter(ExcelFiles files, LayoutCatalog layouts, string binFolder, Options options)
    {
        // data\global\excel -> data\local\lng\eng
        string extracted = Path.GetFullPath(Path.Combine(binFolder, "..", "..", "local", "lng", "eng"));
        string? stringFolder = options["--tbl"] ?? (Directory.Exists(extracted) ? extracted : null);
        StringTables strings = stringFolder == null ? new StringTables() : StringTables.Load(stringFolder);
        return new TableConverter(files, layouts, strings, new Warnings(Console.Error), options["--name-prefix"]);
    }
}
