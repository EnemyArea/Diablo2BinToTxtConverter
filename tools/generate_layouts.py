#!/usr/bin/env python3
"""Generate the converter's layout file from d2decomped's column lists.

  python tools/generate_layouts.py <d2decomped>/components/txtbin/bin_columns.inc \
      src/Diablo2BinToTxtConverter/Layouts/layouts-1.14d.tsv

d2decomped (https://github.com/psi29a/d2decomped, GPL-3.0-or-later) records every call game.exe 1.14d
makes to its own table compiler: the table's name, its record size and the columns it stores. This
script only renames game.exe's numeric field types to readable ones; see docs/bin-format.md.
"""
import re
import sys

COLUMN = re.compile(r'\{\s*"([^"]*)",\s*(0x[0-9a-f]+),\s*(0x[0-9a-f]+),\s*(0x[0-9a-f]+),\s*"([^"]*)"\s*\}')
ARRAY = re.compile(r'inline constexpr Column (kColumns\d+)\[\] = \{(.*?)\n\};', re.S)
TABLE = re.compile(r'\{\s*"([^"]+)",\s*(0x[0-9a-f]+),\s*(kColumns\d+)\s*\}')

# game.exe's field type -> ours. Types that are stored the same way share a name.
TYPES = {
    0x01: 'Text', 0x02: 'Dword', 0x08: 'Dword', 0x03: 'Word', 0x04: 'Byte', 0x06: 'Byte', 0x1a: 'Bit',
    0x09: 'Code', 0x0a: 'KeyCode', 0x11: 'KeyNameWord', 0x12: 'KeyNameDword',
    0x0b: 'LinkDword', 0x13: 'LinkDword', 0x0f: 'LinkWord', 0x14: 'LinkWord', 0x0d: 'LinkByte', 0x15: 'LinkByte',
}
# Columns that game.exe hands to a function of its own, by that function's address.
FUNCTIONS = {
    'fn:6117b0': 'StringId', 'fn:6336a0': 'Parameter', 'fn:651150': 'MonsterSkillMode',
    'fn:657010': 'MonsterComponents', 'fn:659990': 'PresetPlace', 'fn:669080': 'CubeInput', 'fn:6690b0': 'CubeOutput',
}
# Lookup tables game.exe compiles elsewhere (FUN_00612750): each record is just the four-character code.
CODE_TABLES = ['bodylocs', 'colors', 'cubemod', 'cubetype', 'elemtypes', 'hiredesc', 'hitclass',
               'misscalc', 'playerclass', 'skillcalc', 'storepage']


def main(source, target):
    text = open(source, encoding='utf-8').read()
    arrays = {name: COLUMN.findall(body) for name, body in ARRAY.findall(text)}
    lines = ['table\trecord\tcolumn\ttype\toffset\tsize\tlink']
    tables = TABLE.findall(text[text.index('kTables[]'):])
    for table, record, array in tables:
        for name, kind, size, offset, link in arrays[array]:
            if link in FUNCTIONS:
                kind, link = FUNCTIONS[link], ''
            elif link.startswith('calc:'):
                kind, link = 'Formula', link.removeprefix('calc:')
            else:
                kind = TYPES[int(kind, 16)]
            lines.append('\t'.join([table, record, name, kind, offset, str(int(size, 16)), link]))
    for table in CODE_TABLES:
        lines.append('\t'.join([table, '0x4', 'code', 'KeyCode', '0x0', '0', f'{table}:code']))
    with open(target, 'w', encoding='utf-8', newline='\n') as out:
        out.write('\n'.join(lines) + '\n')
    print(f'{len(tables) + len(CODE_TABLES)} tables, {len(lines) - 1} columns -> {target}')


if __name__ == '__main__':
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    main(sys.argv[1], sys.argv[2])
