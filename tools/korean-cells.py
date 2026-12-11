"""Makes the Korean lettering's cells: every character the Korean words use, and every printable ASCII character,
drawn in Galmuri Mono 7 at 8 pixels, white on clear, each in an 8x8 cell, side by side in one row.

The game lays these after the cartridge's own cells in each of its pixel fonts, in that font's colour, for the
characters a font lacks (Engine.Ui.PixelFont.Supplement). Run it again whenever the Korean words change:
    python tools/korean-cells.py
"""
import json
import pathlib

from PIL import Image, ImageDraw, ImageFont

FOLDER = pathlib.Path(__file__).resolve().parent.parent / "godot" / "game" / "fonts" / "korean"
CELL = 8

texts = json.loads((FOLDER / "korean.json").read_text(encoding="utf-8"))
menus = json.loads((FOLDER / "korean_menus.json").read_text(encoding="utf-8"))
used = set("".join(texts.values()) + "".join(menus.values()))
characters = sorted({c for c in used if not c.isspace() and c not in "{}"} | {chr(c) for c in range(33, 127)})

font = ImageFont.truetype(str(FOLDER / "GalmuriMono7.ttf"), CELL)
cells = Image.new("RGBA", (CELL * len(characters), CELL), (0, 0, 0, 0))
draw = ImageDraw.Draw(cells)
draw.fontmode = "1"
for index, character in enumerate(characters):
    # Galmuri's glyphs stand on the cell's second row: one row up, they stand on the first, as the cartridge's letters do.
    draw.text((index * CELL, -1), character, font=font, fill=(255, 255, 255, 255))

cells.save(FOLDER / "cells.png")
(FOLDER / "cells.json").write_text(json.dumps({"characters": "".join(characters)}, ensure_ascii=False) + "\n", encoding="utf-8")
print(f"{len(characters)} characters, {cells.width} pixels across")
