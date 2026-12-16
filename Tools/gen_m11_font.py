#!/usr/bin/env python3
"""Build the M11 UI typeface: GGC Press, a 1930s month-card / letterpress Latin.

The letterforms reuse the same 5 x 7 grid that Tools/gen_ui_art.py already paints into the
world art, so in-game signage and the HUD share one skeleton. The grid is converted to real
TrueType outlines (not a bitmap font) so Unity rasterises it at any size and the 9 u floor
stays sharp at 720p / 1080p / 1440p.

Design decisions:
  * 5 x 7 capitals, 700 / 1000 em cap height, 500 x-height, 800 ascender, -200 descender
  * one cell = 100 units; stems are 100 units = 14 % of cap height: a heavy poster weight
  * lowercase is drawn as small caps at 85 %, a deliberate month-card convention
  * the baseline row is widened by 8 units per side: letterpress ink spread, not a pixel grid
  * advance = 500 + 100 side bearings; space = 300; narrow punctuation keeps its own box

Requires: python3 -m pip install fonttools
Usage:    python3 Tools/gen_m11_font.py
Output:   Assets/Resources/Fonts/GgcPress.ttf
"""

import os

from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "Fonts")
OUT_FILE = os.path.join(OUT_DIR, "GgcPress.ttf")

# 5 x 7 capitals, shared with Tools/gen_ui_art.py GLYPHS.
UPPER = {
    "A": ("01110", "10001", "10001", "11111", "10001", "10001", "10001"),
    "B": ("11110", "10001", "10001", "11110", "10001", "10001", "11110"),
    "C": ("01110", "10001", "10000", "10000", "10000", "10001", "01110"),
    "D": ("11110", "10001", "10001", "10001", "10001", "10001", "11110"),
    "E": ("11111", "10000", "10000", "11110", "10000", "10000", "11111"),
    "F": ("11111", "10000", "10000", "11110", "10000", "10000", "10000"),
    "G": ("01110", "10001", "10000", "10111", "10001", "10001", "01110"),
    "H": ("10001", "10001", "10001", "11111", "10001", "10001", "10001"),
    "I": ("11111", "00100", "00100", "00100", "00100", "00100", "11111"),
    "J": ("00111", "00010", "00010", "00010", "00010", "10010", "01100"),
    "K": ("10001", "10010", "10100", "11000", "10100", "10010", "10001"),
    "L": ("10000", "10000", "10000", "10000", "10000", "10000", "11111"),
    "M": ("10001", "11011", "10101", "10101", "10001", "10001", "10001"),
    "N": ("10001", "11001", "10101", "10011", "10001", "10001", "10001"),
    "O": ("01110", "10001", "10001", "10001", "10001", "10001", "01110"),
    "P": ("11110", "10001", "10001", "11110", "10000", "10000", "10000"),
    "Q": ("01110", "10001", "10001", "10001", "10101", "10010", "01101"),
    "R": ("11110", "10001", "10001", "11110", "10100", "10010", "10001"),
    "S": ("01111", "10000", "10000", "01110", "00001", "00001", "11110"),
    "T": ("11111", "00100", "00100", "00100", "00100", "00100", "00100"),
    "U": ("10001", "10001", "10001", "10001", "10001", "10001", "01110"),
    "V": ("10001", "10001", "10001", "10001", "10001", "01010", "00100"),
    "W": ("10001", "10001", "10001", "10101", "10101", "11011", "10001"),
    "X": ("10001", "10001", "01010", "00100", "01010", "10001", "10001"),
    "Y": ("10001", "01010", "00100", "00100", "00100", "00100", "00100"),
    "Z": ("11111", "00001", "00010", "00100", "01000", "10000", "11111"),
    "0": ("01110", "10001", "10011", "10101", "11001", "10001", "01110"),
    "1": ("00100", "01100", "00100", "00100", "00100", "00100", "01110"),
    "2": ("01110", "10001", "00001", "00010", "00100", "01000", "11111"),
    "3": ("11111", "00010", "00100", "00010", "00001", "10001", "01110"),
    "4": ("00010", "00110", "01010", "10010", "11111", "00010", "00010"),
    "5": ("11111", "10000", "11110", "00001", "00001", "10001", "01110"),
    "6": ("00110", "01000", "10000", "11110", "10001", "10001", "01110"),
    "7": ("11111", "00001", "00010", "00100", "01000", "01000", "01000"),
    "8": ("01110", "10001", "10001", "01110", "10001", "10001", "01110"),
    "9": ("01110", "10001", "10001", "01111", "00001", "00010", "01100"),
    "!": ("00100", "00100", "00100", "00100", "00100", "00000", "00100"),
    "\"": ("01010", "01010", "00000", "00000", "00000", "00000", "00000"),
    "#": ("01010", "11111", "01010", "01010", "11111", "01010", "00000"),
    "$": ("00100", "01111", "10100", "01110", "00101", "11110", "00100"),
    "%": ("11001", "11010", "00100", "01000", "10110", "00110", "00000"),
    "&": ("01100", "10010", "10100", "01000", "10101", "10010", "01101"),
    "'": ("00100", "00100", "00000", "00000", "00000", "00000", "00000"),
    "(": ("00010", "00100", "01000", "01000", "01000", "00100", "00010"),
    ")": ("01000", "00100", "00010", "00010", "00010", "00100", "01000"),
    "*": ("00000", "10101", "01110", "11111", "01110", "10101", "00000"),
    "+": ("00000", "00100", "00100", "11111", "00100", "00100", "00000"),
    ",": ("00000", "00000", "00000", "00000", "00110", "00110", "01100"),
    "-": ("00000", "00000", "00000", "11111", "00000", "00000", "00000"),
    ".": ("00000", "00000", "00000", "00000", "00000", "01100", "01100"),
    "/": ("00001", "00010", "00010", "00100", "01000", "01000", "10000"),
    ":": ("00000", "00110", "00110", "00000", "00110", "00110", "00000"),
    ";": ("00000", "00110", "00110", "00000", "00110", "00110", "01100"),
    "<": ("00010", "00100", "01000", "10000", "01000", "00100", "00010"),
    "=": ("00000", "00000", "11111", "00000", "11111", "00000", "00000"),
    ">": ("01000", "00100", "00010", "00001", "00010", "00100", "01000"),
    "?": ("01110", "10001", "00001", "00010", "00100", "00000", "00100"),
    "@": ("01110", "10001", "10111", "10101", "10111", "10000", "01110"),
    "[": ("00110", "00100", "00100", "00100", "00100", "00100", "00110"),
    "\\": ("10000", "01000", "01000", "00100", "00010", "00010", "00001"),
    "]": ("01100", "00100", "00100", "00100", "00100", "00100", "01100"),
    "^": ("00100", "01010", "10001", "00000", "00000", "00000", "00000"),
    "_": ("00000", "00000", "00000", "00000", "00000", "00000", "11111"),
    "`": ("01000", "00100", "00000", "00000", "00000", "00000", "00000"),
    "{": ("00010", "00100", "00100", "01000", "00100", "00100", "00010"),
    "|": ("00100", "00100", "00100", "00100", "00100", "00100", "00100"),
    "}": ("01000", "00100", "00100", "00010", "00100", "00100", "01000"),
    "~": ("00000", "00000", "01000", "10101", "00010", "00000", "00000"),
}

NARROW = "!.,:;'|`"
SPACE_ADVANCE = 300
CELL = 100
CAP_ROWS = 7
SCALE_SMALL = 0.85
ADVANCE = 600


def runs(row):
    """Horizontal runs of 1s in a bitmap row, as (start, end) half-open cell indices."""
    out = []
    start = -1
    for i, ch in enumerate(row + "0"):
        if ch == "1" and start < 0:
            start = i
        elif ch != "1" and start >= 0:
            out.append((start, i))
            start = -1
    return out


def glyph_contours(bitmap, scale=1.0, ink_spread=True):
    """Cell runs -> TrueType contours. Bottom row gets 8 units of letterpress spread."""
    contours = []
    rows = len(bitmap)
    for r, row in enumerate(bitmap):
        y0 = (rows - r - 1) * CELL * scale
        y1 = y0 + CELL * scale
        for c0, c1 in runs(row):
            x0 = c0 * CELL * scale
            x1 = c1 * CELL * scale
            if ink_spread and r == rows - 1:
                x0 -= 8 * scale
                x1 += 8 * scale
                y0 -= 6 * scale
            contours.append((x0, y0, x1, y1))
    return contours


def build_glyph(bitmap, advance, scale=1.0):
    """Centre the inked box inside the advance so narrow punctuation never overlaps."""
    contours = glyph_contours(bitmap, scale)
    if not contours:
        return TTGlyphPen(None).glyph()

    ink_min = min(c[0] for c in contours)
    ink_max = max(c[2] for c in contours)
    shift = (advance - (ink_max - ink_min)) * 0.5 - ink_min

    pen = TTGlyphPen(None)
    for x0, y0, x1, y1 in contours:
        x0 += shift
        x1 += shift
        pen.moveTo((x0, y0))
        pen.lineTo((x0, y1))
        pen.lineTo((x1, y1))
        pen.lineTo((x1, y0))
        pen.closePath()
    return pen.glyph()


def main():
    os.makedirs(OUT_DIR, exist_ok=True)

    glyphs = {".notdef": TTGlyphPen(None).glyph()}
    metrics = {".notdef": (600, 40)}
    cmap = {}
    order = [".notdef"]

    def add(name, bitmap, advance, scale=1.0):
        glyphs[name] = build_glyph(bitmap, advance, scale)
        metrics[name] = (advance, 0)
        order.append(name)

    for ch, bitmap in UPPER.items():
        advance = 340 if ch in NARROW else ADVANCE
        add("uni%04X" % ord(ch), bitmap, advance)
        cmap[ord(ch)] = "uni%04X" % ord(ch)

    # lowercase -> small caps (month-card convention), 85 % size on the same baseline
    for ch in UPPER:
        if ch.isalpha():
            name = "uni%04X" % ord(ch.lower())
            add(name, UPPER[ch], int(round(ADVANCE * 0.92)), SCALE_SMALL)
            cmap[ord(ch.lower())] = name

    space = TTGlyphPen(None).glyph()
    glyphs["space"] = space
    metrics["space"] = (SPACE_ADVANCE, 0)
    order.append("space")
    cmap[32] = "space"

    fb = FontBuilder(1000, isTTF=True)
    fb.setupGlyphOrder(order)
    fb.setupCharacterMap(cmap)
    fb.setupGlyf(glyphs)
    fb.setupHorizontalMetrics(metrics)
    fb.setupHorizontalHeader(ascent=800, descent=-200, lineGap=80)
    fb.setupNameTable({
        "familyName": "GGC Press",
        "styleName": "Regular",
        "uniqueFontIdentifier": "GGC Press Regular; M11; 2026",
        "fullName": "GGC Press Regular",
        "psName": "GGCPress-Regular",
        "version": "Version 1.000",
        "copyright": "GGC-Art v1.0 / M11 month-card UI face",
    })
    fb.setupOS2(
        sTypoAscender=800,
        sTypoDescender=-200,
        sTypoLineGap=80,
        usWinAscent=800,
        usWinDescent=200,
        sxHeight=500,
        sCapHeight=700,
        achVendID="GGC ",
        fsSelection=0x40,
        usWeightClass=600,
    )
    fb.setupPost()
    fb.setupMaxp()
    fb.save(OUT_FILE)

    print("wrote %s (%d glyphs, %d cmapped)" % (OUT_FILE, len(order), len(cmap)))
    print("size %.1f KB" % (os.path.getsize(OUT_FILE) / 1024.0))


if __name__ == "__main__":
    main()
