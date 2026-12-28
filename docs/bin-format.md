# The .bin format of Diablo II 1.14d

How the game stores the tables of `data\global\excel`. All numbers are little-endian. Functions are given by their
address in `game.exe` 1.14d; the findings are from [d2decomped](https://github.com/psi29a/d2decomped).

## File

| Size | Content |
|---|---|
| 4 | Number of rows |
| rows × record size | One record per row, all of the same size |

There is no header, no version and no column names. The record size follows from the file's length; everything else
has to be known. That is what [`layouts-1.14d.tsv`](../src/Diablo2BinToTxtConverter/Layouts/layouts-1.14d.tsv) is for.

Rows are in the order of the `.txt`, without the lines that say `Expansion` in the first column. `Levels.txt`
is compiled into two files with the same rows, `levels.bin` and `leveldefs.bin`.

## Layout file

Tab-separated, one line per column:

| Field | Meaning |
|---|---|
| `table` | File name without extension |
| `record` | Record size in bytes |
| `column` | Name in the `.txt` header |
| `type` | See below |
| `offset` | Position in the record (for the special types: index among the columns of that type) |
| `size` | Length of a `Text`, bit number of a `Bit`, otherwise 0 |
| `link` | The table and column a row number refers to (`skills:skill`), or the code file of a `Formula` |

If a mod changed a table's records, copy that table's lines to a new file (keep the header line), change them and pass
the file with `--layouts`.

## Types

The numbers are the ones `game.exe` uses in its column lists (`FUN_006bd780`).

| Type | game.exe | Stored as |
|---|---|---|
| `Text` | 0x01 | Characters, ended by a NUL if shorter than `size` |
| `Dword`, `Word`, `Byte` | 0x02 and 0x08, 0x03, 0x04 and 0x06 | A number of 4, 2 or 1 bytes. The file doesn't tell -1 from 255 |
| `Bit` | 0x1a | Bit `size % 8` of the byte at `offset + size / 8` |
| `Code` | 0x09 | Four characters, padded with spaces |
| `KeyCode` | 0x0a | The row's own code, four characters |
| `KeyNameWord`, `KeyNameDword` | 0x11, 0x12 | The number of the row's own name; the name itself isn't stored |
| `LinkDword`, `LinkWord`, `LinkByte` | 0x0b and 0x13, 0x0f and 0x14, 0x0d and 0x15 | A row number in the linked table. All bits set: none |
| `StringId` | 0x16 | The number of a string, see below |
| `Formula` | 0x19 | Position in the code file. All bits set: none |
| `Parameter` | 0x19 with `FUN_006336a0` | A number. The `.txt` may also have the name of a skill, monster type or state, stored as its row |
| `MonsterSkillMode`, `MonsterComponents`, `PresetPlace`, `CubeInput`, `CubeOutput` | 0x17 | Structures of their own, see [`SpecialColumns.cs`](../src/Diablo2BinToTxtConverter/Decoding/SpecialColumns.cs) |

## Row numbers

A link's number is the row in the linked table, with these exceptions:

- **Names** (tables whose key is a `KeyName`, and `events`, `monai`, `monplace`, `sounds`): a name that occurred before
  doesn't get a new number. Only the first 31 characters count, and upper and lower case are the same.
- **`items:code`** counts through `weapons`, `armor` and `misc`, in this order.
- **`treasureclassex:Treasure Class`** starts with classes the game makes up itself: one without a name, then
  `<code>3`, `<code>6` ... `<code>96` for every row of `itemtypes` with `TreasureClass` set. The rows of the table follow.
- **`list:range`** is built into the game: `none`, `h2h`, `rng`, `both`, `loc`.

## String numbers

The entry's index in its `.tbl` plus a base: 0 for `string.tbl`, 10000 for `patchstring.tbl`, 20000 for
`expansionstring.tbl`. When looking up a key, the game searches `patchstring`, then `expansionstring`, then `string`
(`FUN_00524d30`). An empty cell or an unknown key is stored as 0x1506.

## Formulas

Formulas are compiled to bytecode for a stack machine (`FUN_006c0bc0`) and stored in `skillscode.bin`,
`skilldesccode.bin`, `misscode.bin` and `itemscode.bin`. These files have no header.

| Opcode | Followed by | Effect |
|---|---|---|
| 0x00, 0x02, 0x03 | | End |
| 0x01 | function, 1 byte | Takes the arguments off the stack, puts the result back |
| 0x04, 0x05, 0x06 | 1 byte, 2 or 4 bytes signed | Puts a named value on the stack: a row of `skillcalc` (`misscalc` for missiles) |
| 0x07, 0x08, 0x09 | 1, 2 or 4 bytes, signed | Puts a constant on the stack |
| 0x0a ... 0x0f | | `<` `>` `<=` `>=` `==` `!=` |
| 0x10 ... 0x14 | | `+` `-` `*` `/` `^` |
| 0x15 | | Negates the top value |
| 0x16 | | `a ? b : c` |

Functions, by number: `min`, `max`, `rand`, `skill`, `miss`, `stat`, `sklvl`. In `itemscode.bin`: `min`, `max`, `rand`,
`stat`. `sklvl` has three arguments, the others two. The first argument of `skill`, `miss`, `stat` and `sklvl` is a
row number, the others select the value: a row of `skillcalc` or `misscalc`, or for `stat` a number (skills: 1 `base`,
2 `mod`, otherwise `accr`; items: 1 `accr`, 2 `mod`, otherwise `base`).

Example: `par1*(lvl-1)` is `par1`, `lvl`, `1`, `-`, `*`, end.
