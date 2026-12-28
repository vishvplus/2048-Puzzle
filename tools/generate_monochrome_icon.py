"""Draws the single-colour launcher icon that Android tints for themed icons (Resources/AppIcon/appiconmono.svg).

The same four tilted tiles as the colour icon (tools/Puzzle2048.Preview --icons), with the numbers cut out.
Uses the game's own glyph data.
"""
import math
import pathlib
import re

ROOT = pathlib.Path(__file__).resolve().parent.parent / "src"
GLYPHS = (ROOT / "Puzzle2048.Rendering/GlyphData.g.cs").read_text()
CANVAS, GROUP, CAP = 1024, 0.46 * 1024, 700
GAP = GROUP * 0.05
TILE = (GROUP - GAP) / 2
TILES = [("2", -5), ("0", 4), ("4", 4), ("8", -5)]


def turned(x, y, cx, cy, degrees):
    a = math.radians(degrees)
    return f"{cx + (x - cx) * math.cos(a) - (y - cy) * math.sin(a):.2f} {cy + (x - cx) * math.sin(a) + (y - cy) * math.cos(a):.2f}"


def glyph(char, cx, cy, height, tilt):
    advance, outline = re.search(r"\['%s'\] = new GlyphShape\((\d+), \"([^\"]+)\"" % char, GLYPHS).groups()
    s = height / CAP
    x0, base, out = cx - int(advance) * s / 2, cy + height / 2, []
    for command, numbers in re.findall(r"([MLQCZ])([^MLQCZ]*)", outline):
        n = [int(v) for v in numbers.split()]
        out.append(command + " ".join(turned(x0 + x * s, base - y * s, cx, cy, tilt) for x, y in zip(n[::2], n[1::2])))
    return "".join(out)


def tile(cx, cy, tilt):
    h, r = TILE / 2, TILE * 0.26
    corners = [((-h, -h + r), (-h, -h), (-h + r, -h)), ((h - r, -h), (h, -h), (h, -h + r)),
               ((h, h - r), (h, h), (h - r, h)), ((-h + r, h), (-h, h), (-h, h - r))]
    out = ""
    for i, points in enumerate(corners):
        a, b, c = (turned(cx + x, cy + y, cx, cy, tilt) for x, y in points)
        out += ("M" if i == 0 else "L") + f"{a}Q{b} {c}"
    return out + "Z"


path = ""
for i, (char, tilt) in enumerate(TILES):
    cx = CANVAS / 2 + (i % 2 - 0.5) * (TILE + GAP)
    cy = CANVAS / 2 + (i // 2 - 0.5) * (TILE + GAP)
    path += tile(cx, cy, tilt) + glyph(char, cx, cy, TILE * 0.6, tilt)

svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{CANVAS}" height="{CANVAS}" viewBox="0 0 {CANVAS} {CANVAS}">'
       f'<path fill="#FFFFFF" fill-rule="evenodd" d="{path}"/></svg>\n')
(ROOT / "Puzzle2048.App/Resources/AppIcon/appiconmono.svg").write_text(svg)
