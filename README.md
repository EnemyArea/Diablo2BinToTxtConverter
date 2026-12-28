# Diablo 2 bin to txt converter

Diablo II keeps its game data (skills, monsters, items, drops, ...) in tables. You can edit them as `.txt`
files, and the game compiles them to `.bin`. This tool turns the `.bin` files back into `.txt`, for example
to study the original game's tables, to recover the lost `.txt` files of your own mod, or to keep an old mod
playable for yourself.

It is made for **Lord of Destruction 1.14d**, the last version of the original game, and converts 83 tables,
including skill formulas and Horadric Cube recipes. Diablo II: Resurrected uses different
records and isn't supported.

## Private use, and sharing only with permission

This tool is for the original game's files, for your own mods, and for private use: repairing a mod you like,
even an abandoned one, so that you can keep playing it yourself.

Don't publish or pass on someone else's mod, its converted tables or a changed version of it unless the author has
explicitly allowed it. Many authors ship only `.bin` files to protect their work. An author who can't be reached has
not given permission, and that includes abandoned mods.

## What you need

- The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (Windows, Linux or macOS)
- Your own copy of the game. This repository contains no game files.
- An MPQ tool such as [Ladik's MPQ Editor](http://www.zezula.net/en/mpq/download.html), to extract these folders:
  - `data\global\excel` from the mod: the `.bin` files, **including** `skillscode.bin`, `skilldesccode.bin`,
    `misscode.bin` and `itemscode.bin`, which contain the formulas
  - `data\global\excel` from the original game: the `.txt` files (see [Reference files](#reference-files))
  - `data\local\lng\eng`: the string tables (`.tbl`), from the mod if it has its own

  The original files are spread over `patch_d2.mpq`, `d2exp.mpq` and `d2data.mpq`. If a file is in more than one,
  the first of these has the current version.

## Usage

```
git clone https://github.com/EnemyArea/Diablo2BinToTxtConverter.git
cd Diablo2BinToTxtConverter
dotnet publish src/Diablo2BinToTxtConverter -o artifacts
```

Convert all tables of a mod:

```
artifacts/Diablo2BinToTxtConverter convert mod/data/global/excel --txt original/data/global/excel --out converted --name-prefix my_
```

| Command | What it does |
|---|---|
| `convert <file.bin or folder> --out <folder>` | Writes the `.txt` files |
| `verify <folder>` | Converts each `.bin` that has its `.txt` next to it and lists the cells that differ |
| `info <file.bin>` | Shows the row count, the record size and whether there is a matching layout |

| Option for `convert` | Meaning |
|---|---|
| `--txt <folder>` | The reference `.txt` files. Without it, those next to the `.bin` are used |
| `--tbl <folder>` | The string tables. Found automatically if the files are in `data/global/excel` and `data/local/lng/eng` |
| `--name-prefix <text>` | Makes up names for rows a mod has added: `my_` gives `my_skills_357` instead of a number |
| `--layouts <file.tsv>` | Layouts for tables whose records a mod has changed |

## Reference files

A `.bin` doesn't contain everything. Missing are the column names, the comment columns, the `Expansion` lines and
**the names of the rows**: `skills.bin` refers to Fire Bolt as row 36 and doesn't say what row 36 is called.
The converter takes these from the reference `.txt` files. All values the game uses still come from the `.bin`.

- Use the `.txt` files of the game version the mod is based on.
- Rows are matched **by position**. Most mods add their rows at the end, and that works. If a mod inserted or
  removed rows in between, the names and comments after that point are wrong.
- Without reference files you still get every value, but numbers instead of most names.

Where a reference cell means the same as the stored value, its spelling is kept (`5`, `05` and `+5`, or an empty
cell and `0`). That way a diff against the reference shows what the mod really changed.

## How exact is it?

Checked with the original 1.14d files, which come as both `.bin` and `.txt`: 76 of 83 tables come out
identical. In the other seven, 95 cells are spelled differently:

- Formulas lose brackets they don't need: `(lvl*par8)` becomes `lvl*par8`.
- Mistakes in the original show what the game made of them: the formula `par34` is stored as `par3`, a space in a
  number column as 240, and the code `staff` as `staf`.

You can repeat this with `verify` on your own files. The original 1.10 tables have the same records, so mods for
1.10 can be converted as well.

**Not converted:** `sounds`, `events`, `monai` and `monplace`. Their `.bin` only has row numbers; the game reads the
rest from the `.txt`. A mod that changed them has to ship the `.txt`.

## Working on the code

| Path | Content |
|---|---|
| [`docs/bin-format.md`](docs/bin-format.md) | The file format, useful for writing your own tools in any language |
| [`Layouts/layouts-1.14d.tsv`](src/Diablo2BinToTxtConverter/Layouts/layouts-1.14d.tsv) | Every column of every table, as plain text |
| `src/Diablo2BinToTxtConverter/Tables` | Reads and writes the files: `.bin`, `.txt`, `.tbl` |
| `src/Diablo2BinToTxtConverter/Decoding` | Turns stored values back into text |
| `src/Diablo2BinToTxtConverter/TableConverter.cs` | Puts a whole table together; the best place to start reading |
| `tests` | Unit tests with made-up tables: `dotnet test` |
| `tools/generate_layouts.py` | Regenerates the layouts from d2decomped |

## Credits and license

The table layouts, and the knowledge of how the game compiles its tables, come from
[d2decomped](https://github.com/psi29a/d2decomped). Parts of the decoding are ported from it, so this
project is under the same license, the [GPL-3.0-or-later](LICENSE). Versions up to commit `ada8d27` were
released under the MIT license.

Diablo II is a trademark of Blizzard Entertainment. This project isn't affiliated with Blizzard.
