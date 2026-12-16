#!/usr/bin/env python3
"""Generate the M9 UI skin + brand art (GGC-Art v1.0 sections 1 and 6, P1-8 / P2-3 / P2-4).

No PIL / numpy in the build environment, so this file carries its own rasteriser (hard edges,
binary alpha, palette-exact colours) and a minimal PNG writer, same contract as the earlier
generators.

Output (Assets/Resources/Art/UI/, PPU 4 => 4 px = 1 u):

  ui_panel_paper      96 x 96   9-slice border 20 px (5 u)   paper card, ink contour, brass pins
  ui_panel_ink        96 x 96   9-slice border 20 px         ink card for the credits / pause
  ui_btn_idle         96 x 48   9-slice border 12 px (3 u)   paper button
  ui_btn_hover        96 x 48   9-slice border 12 px         gold inner ring
  ui_btn_active       96 x 48   9-slice border 12 px         crimson (primary CTA)
  ui_btn_locked       96 x 48   9-slice border 12 px         paper-2 + ink hatch
  ui_slot_frame       48 x 24   9-slice border  8 px (2 u)   weapon slot chip
  ui_slot_active      48 x 24   9-slice border  8 px         active weapon chip
  ui_bar_frame        64 x 16   9-slice border  8 px (2 u)   hp / revive / boss trough
  ui_bar_fill_hp      32 x 12                               crimson fill, 3 shades
  ui_bar_fill_gold    32 x 12                               gold fill (revive / charge)
  ui_bar_fill_jade    32 x 12                               jade fill (aux)
  ui_boss_frame      160 x 40   9-slice border 20 px (5 u)   boss plate, brass inner rule
  ui_stamp_frame     128 x 48   9-slice border 12 px         clear / checkpoint stamp, open centre
  ui_icon_*           32 x 32                               11 icons, ink line art + one accent
  ui_logo_title      512 x 128                              SHANGHAI NOIR lock-up
  ui_menu_daycard    640 x 360                              month-card day scene (menu backdrop)
  ui_menu_photo      192 x 128                              month-card inset portrait for the menu

Usage: python3 Tools/gen_ui_art.py
"""

import os
import struct
import sys
import zlib
from math import sin, cos, pi

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "UI")
PREVIEW_DIR = os.path.join(ROOT, "Docs", "ArtPreview")

# GGC-Art v1.0 section 1, sRGB hex. Every opaque pixel must be one of these.
HEX = {
    "ink": "14100E", "ink2": "2A211C", "paper": "F3E5CB", "paper2": "D9C6A6",
    "white": "FFF6DC", "sky0": "08232A", "sky1": "12424A", "sky2": "256A67",
    "far": "2C6568", "moon": "FBF0CE", "brick": "7A3B32", "brick_lt": "9A5448",
    "brick_dk": "4E241F", "plaster": "A8804F", "wood": "8A5A32", "wood_lt": "B47C48",
    "iron": "3E454E", "brass": "D9A441", "jade": "2E8C74", "lantern": "D8382B",
    "lamp": "F6C877", "window": "FFE3A8", "crimson": "C8322B", "gold": "E8B44A",
    "skin": "EBB98D", "skin_dk": "C98D66",
    "blood": "B01B1B", "blood_lt": "E23B2E", "blood_dk": "6E0E0E",
    "splat": "8E1117", "smoke": "8C7E6C",
}
C = {k: (int(v[0:2], 16), int(v[2:4], 16), int(v[4:6], 16)) for k, v in HEX.items()}
INK = C["ink"]
PAPER = C["paper"]
PAPER2 = C["paper2"]
WHITE = C["white"]
BRASS = C["brass"]
GOLD = C["gold"]
CRIMSON = C["crimson"]
JADE = C["jade"]
LANTERN = C["lantern"]
BRICK = C["brick"]
BRICK_DK = C["brick_dk"]
BRICK_LT = C["brick_lt"]
PLASTER = C["plaster"]
WINDOW = C["window"]
LAMP = C["lamp"]
MOON = C["moon"]
SKIN = C["skin"]
SKIN_DK = C["skin_dk"]
IRON = C["iron"]
SMOKE = C["smoke"]
WOOD = C["wood"]
WOOD_LT = C["wood_lt"]
INK2 = C["ink2"]
BLOOD_LT = C["blood_lt"]
BLOOD_DK = C["blood_dk"]
FAR = C["far"]

# 9-slice border in source pixels (1 u = 4 px).
BORDER = {
    "ui_panel_paper": 20,
    "ui_panel_ink": 20,
    "ui_btn_idle": 12,
    "ui_btn_hover": 12,
    "ui_btn_active": 12,
    "ui_btn_locked": 12,
    "ui_slot_frame": 8,
    "ui_slot_active": 8,
    "ui_bar_frame": 8,
    "ui_boss_frame": 20,
    "ui_stamp_frame": 12,
}

CANVAS = {
    "ui_panel_paper": (96, 96),
    "ui_panel_ink": (96, 96),
    "ui_btn_idle": (96, 48),
    "ui_btn_hover": (96, 48),
    "ui_btn_active": (96, 48),
    "ui_btn_locked": (96, 48),
    "ui_slot_frame": (48, 24),
    "ui_slot_active": (48, 24),
    "ui_bar_frame": (64, 16),
    "ui_bar_fill_hp": (32, 12),
    "ui_bar_fill_gold": (32, 12),
    "ui_bar_fill_jade": (32, 12),
    "ui_boss_frame": (160, 40),
    "ui_stamp_frame": (128, 48),
    "ui_icon_hp": (32, 32),
    "ui_icon_ammo": (32, 32),
    "ui_icon_weapon": (32, 32),
    "ui_icon_molotov": (32, 32),
    "ui_icon_boss": (32, 32),
    "ui_icon_clock": (32, 32),
    "ui_icon_lock": (32, 32),
    "ui_icon_check": (32, 32),
    "ui_icon_pause": (32, 32),
    "ui_icon_star": (32, 32),
    "ui_icon_wave": (32, 32),
    "ui_logo_title": (512, 160),
    "ui_menu_daycard": (640, 360),
    "ui_menu_photo": (192, 128),
}

ICONS = [k for k in CANVAS if k.startswith("ui_icon_")]


# ---------------------------------------------------------------- rasteriser


class Canvas(object):
    def __init__(self, w, h):
        self.w = w
        self.h = h
        self.buf = bytearray(w * h * 4)

    def px(self, x, y, color):
        if 0 <= x < self.w and 0 <= y < self.h:
            i = (y * self.w + x) * 4
            self.buf[i:i + 4] = bytes((color[0], color[1], color[2], 255))

    def rect(self, x0, y0, x1, y1, color):
        """Half-open rectangle, clipped."""
        ax = max(0, int(x0))
        ay = max(0, int(y0))
        bx = min(self.w, int(x1))
        by = min(self.h, int(y1))
        if bx <= ax or by <= ay:
            return
        row = bytes((color[0], color[1], color[2], 255)) * (bx - ax)
        for y in range(ay, by):
            i = (y * self.w + ax) * 4
            self.buf[i:i + len(row)] = row

    def frame(self, x0, y0, x1, y1, t, color):
        self.rect(x0, y0, x1, y0 + t, color)
        self.rect(x0, y1 - t, x1, y1, color)
        self.rect(x0, y0, x0 + t, y1, color)
        self.rect(x1 - t, y0, x1, y1, color)

    def disc(self, cx, cy, r, color):
        r2 = r * r
        for y in range(int(cy - r) - 1, int(cy + r) + 2):
            for x in range(int(cx - r) - 1, int(cx + r) + 2):
                dx = x + 0.5 - cx
                dy = y + 0.5 - cy
                if dx * dx + dy * dy <= r2:
                    self.px(x, y, color)

    def ring(self, cx, cy, r, t, color):
        ro = r
        ri = max(0.0, r - t)
        for y in range(int(cy - ro) - 1, int(cy + ro) + 2):
            for x in range(int(cx - ro) - 1, int(cx + ro) + 2):
                dx = x + 0.5 - cx
                dy = y + 0.5 - cy
                d2 = dx * dx + dy * dy
                if ri * ri <= d2 <= ro * ro:
                    self.px(x, y, color)

    def line(self, x0, y0, x1, y1, t, color):
        steps = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
        for i in range(steps + 1):
            f = i / float(steps)
            self.rect(int(x0 + (x1 - x0) * f), int(y0 + (y1 - y0) * f), 
                      int(x0 + (x1 - x0) * f) + t, int(y0 + (y1 - y0) * f) + t, color)

    def tri(self, p0, p1, p2, color):
        xs = [p0[0], p1[0], p2[0]]
        ys = [p0[1], p1[1], p2[1]]
        x0, x1 = int(min(xs)), int(max(xs)) + 1
        y0, y1 = int(min(ys)), int(max(ys)) + 1
        d = (p1[0] - p0[0]) * (p2[1] - p0[1]) - (p2[0] - p0[0]) * (p1[1] - p0[1])
        if abs(d) < 1e-6:
            return
        for y in range(max(0, y0), min(self.h, y1)):
            for x in range(max(0, x0), min(self.w, x1)):
                px = x + 0.5
                py = y + 0.5
                a = ((p1[0] - px) * (p2[1] - py) - (p2[0] - px) * (p1[1] - py)) / d
                b = ((p2[0] - px) * (p0[1] - py) - (p0[0] - px) * (p2[1] - py)) / d
                c = 1.0 - a - b
                if a >= 0 and b >= 0 and c >= 0:
                    self.px(x, y, color)


def write_png(path, canvas):
    w, h, buf = canvas.w, canvas.h, canvas.buf
    raw = bytearray()
    for y in range(h):
        raw.append(0)
        raw += buf[y * w * 4:(y + 1) * w * 4]
    comp = zlib.compress(bytes(raw), 9)

    def chunk(tag, data):
        return (struct.pack(">I", len(data)) + tag + data +
                struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF))

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    png = (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", comp) +
           chunk(b"IEND", b""))
    with open(path, "wb") as handle:
        handle.write(png)


# ---------------------------------------------------------------- 5x7 font


GLYPHS = {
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
    "-": ("00000", "00000", "00000", "11111", "00000", "00000", "00000"),
    ".": ("00000", "00000", "00000", "00000", "00000", "01100", "01100"),
    ":": ("00000", "00110", "00110", "00000", "00110", "00110", "00000"),
    "/": ("00001", "00010", "00010", "00100", "01000", "01000", "10000"),
    "!": ("00100", "00100", "00100", "00100", "00100", "00000", "00100"),
    "'": ("00100", "00100", "00000", "00000", "00000", "00000", "00000"),
    "+": ("00000", "00100", "00100", "11111", "00100", "00100", "00000"),
    " ": ("000", "000", "000", "000", "000", "000", "000"),
}


SMALL = {
    "A": ("010", "101", "111", "101", "101"), "B": ("110", "101", "110", "101", "110"),
    "C": ("011", "100", "100", "100", "011"), "D": ("110", "101", "101", "101", "110"),
    "E": ("111", "100", "110", "100", "111"), "F": ("111", "100", "110", "100", "100"),
    "G": ("011", "100", "101", "101", "011"), "H": ("101", "101", "111", "101", "101"),
    "I": ("111", "010", "010", "010", "111"), "J": ("001", "001", "001", "101", "010"),
    "K": ("101", "101", "110", "101", "101"), "L": ("100", "100", "100", "100", "111"),
    "M": ("101", "111", "111", "101", "101"), "N": ("101", "111", "111", "111", "101"),
    "O": ("010", "101", "101", "101", "010"), "P": ("110", "101", "110", "100", "100"),
    "Q": ("010", "101", "101", "110", "011"), "R": ("110", "101", "110", "101", "101"),
    "S": ("011", "100", "010", "001", "110"), "T": ("111", "010", "010", "010", "010"),
    "U": ("101", "101", "101", "101", "111"), "V": ("101", "101", "101", "101", "010"),
    "W": ("101", "101", "111", "111", "101"), "X": ("101", "101", "010", "101", "101"),
    "Y": ("101", "101", "010", "010", "010"), "Z": ("111", "001", "010", "100", "111"),
    "0": ("111", "101", "101", "101", "111"), "1": ("010", "110", "010", "010", "111"),
    "2": ("111", "001", "111", "100", "111"), "3": ("111", "001", "011", "001", "111"),
    "4": ("101", "101", "111", "001", "001"), "5": ("111", "100", "111", "001", "111"),
    "6": ("011", "100", "111", "101", "111"), "7": ("111", "001", "010", "010", "010"),
    "8": ("111", "101", "111", "101", "111"), "9": ("111", "101", "111", "001", "110"),
    "-": ("000", "000", "111", "000", "000"), ".": ("000", "000", "000", "000", "010"),
    ":": ("000", "010", "000", "010", "000"), "/": ("001", "001", "010", "100", "100"),
    "!": ("010", "010", "010", "000", "010"), "+": ("000", "010", "111", "010", "000"),
    " ": ("00", "00", "00", "00", "00"),
}


def small_width(value, scale, gap=1):
    total = 0
    for ch in value:
        total += (len(SMALL.get(ch, SMALL[" "])[0]) + gap) * scale
    return max(0, total - gap * scale)


def draw_small(c, x, y, value, scale, color, gap=1):
    cx = x
    for ch in value:
        glyph = SMALL.get(ch, SMALL[" "])
        for row in range(5):
            for col in range(len(glyph[row])):
                if glyph[row][col] == "1":
                    c.rect(cx + col * scale, y + row * scale,
                           cx + (col + 1) * scale, y + (row + 1) * scale, color)
        cx += (len(glyph[0]) + gap) * scale


def small_center(c, cx, y, value, scale, color, gap=1):
    draw_small(c, cx - small_width(value, scale, gap) // 2, y, value, scale, color, gap)


def text_width(value, scale, gap=1):
    total = 0
    for ch in value:
        glyph = GLYPHS.get(ch, GLYPHS[" "])
        total += (len(glyph[0]) + gap) * scale
    return max(0, total - gap * scale)


def draw_text(c, x, y, value, scale, color, gap=1, outline=0, outline_color=INK,
              shadow=0, shadow_color=BRASS):
    """Chunky 5x7 font. outline/shadow are pixel offsets in source space."""
    if shadow:
        _text_pass(c, x + shadow, y + shadow, value, scale, shadow_color, gap, 0)
    if outline:
        _text_pass(c, x, y, value, scale, outline_color, gap, outline)
    _text_pass(c, x, y, value, scale, color, gap, 0)


def _text_pass(c, x, y, value, scale, color, gap, grow):
    cx = x
    for ch in value:
        glyph = GLYPHS.get(ch, GLYPHS[" "])
        gw = len(glyph[0])
        for row in range(7):
            for col in range(gw):
                if glyph[row][col] == "1":
                    c.rect(cx + col * scale - grow, y + row * scale - grow,
                           cx + (col + 1) * scale + grow, y + (row + 1) * scale + grow, color)
        cx += (gw + gap) * scale
    return cx


def text_center(c, cx, y, value, scale, color, gap=1, outline=0, outline_color=INK,
                shadow=0, shadow_color=BRASS):
    draw_text(c, cx - text_width(value, scale, gap) // 2, y, value, scale, color, gap,
              outline, outline_color, shadow, shadow_color)


# ---------------------------------------------------------------- 9-slice parts


def panel_paper():
    c = Canvas(96, 96)
    c.rect(0, 0, 96, 96, PAPER)
    # ink contour 2.4 u = 9.6 -> 10 px, kept inside the canvas so 9-slice corners are solid
    c.frame(0, 0, 96, 96, 10, INK)
    c.frame(11, 11, 85, 85, 2, PAPER2)
    # brass corner pins live in the 20 px corner region
    for (px, py) in ((15, 15), (75, 15), (15, 75), (75, 75)):
        c.rect(px, py, px + 6, py + 6, BRASS)
        c.rect(px + 1, py + 1, px + 5, py + 5, GOLD)
    return c


def panel_ink():
    c = Canvas(96, 96)
    c.rect(0, 0, 96, 96, INK2)
    c.frame(0, 0, 96, 96, 10, INK)
    c.frame(11, 11, 85, 85, 2, BRASS)
    for (px, py) in ((15, 15), (75, 15), (15, 75), (75, 75)):
        c.rect(px, py, px + 6, py + 6, INK)
        c.rect(px + 2, py + 2, px + 4, py + 4, GOLD)
    return c


def button(kind):
    c = Canvas(96, 48)
    fill = PAPER
    if kind == "active":
        fill = CRIMSON
    elif kind == "locked":
        fill = PAPER2
    c.rect(0, 0, 96, 48, fill)
    c.frame(0, 0, 96, 48, 8, INK)
    if kind == "idle":
        c.rect(9, 9, 87, 11, PAPER2)
        c.rect(9, 39, 87, 41, PAPER2)
        c.rect(12, 12, 18, 18, BRASS)
        c.rect(78, 12, 84, 18, BRASS)
    elif kind == "hover":
        c.frame(10, 10, 86, 38, 2, GOLD)
        c.rect(12, 12, 18, 18, CRIMSON)
        c.rect(78, 12, 84, 18, CRIMSON)
    elif kind == "active":
        c.frame(10, 10, 86, 38, 2, PAPER)
        c.rect(9, 36, 87, 40, BLOOD_DK)
        c.rect(12, 12, 18, 18, PAPER)
        c.rect(78, 12, 84, 18, PAPER)
    else:  # locked
        for x in range(-16, 96, 12):
            for y in range(48):
                xx = x + y
                if 10 <= xx < 86 and 10 <= y < 38 and (y % 12) < 2:
                    c.px(xx, y, PAPER)
        c.rect(12, 12, 18, 18, INK)
        c.rect(78, 12, 84, 18, INK)
    return c


def slot(active):
    c = Canvas(48, 24)
    c.rect(0, 0, 48, 24, CRIMSON if active else PAPER)
    c.frame(0, 0, 48, 24, 6, INK)
    if active:
        c.frame(7, 7, 41, 17, 2, PAPER)
    else:
        c.rect(7, 7, 41, 9, PAPER2)
    return c


def bar_frame():
    c = Canvas(64, 16)
    c.rect(0, 0, 64, 16, PAPER2)
    c.frame(0, 0, 64, 16, 6, INK)
    c.frame(7, 7, 57, 9, 1, PAPER)
    return c


def bar_fill(name, body, light, dark):
    c = Canvas(32, 12)
    c.rect(0, 0, 32, 12, body)
    c.rect(0, 0, 32, 3, light)
    c.rect(0, 9, 32, 12, dark)
    return c


def boss_frame():
    c = Canvas(160, 40)
    c.rect(0, 0, 160, 40, PAPER)
    c.frame(0, 0, 160, 40, 10, INK)
    c.frame(11, 11, 149, 29, 2, BRASS)
    # corner studs + tooth marks, all inside the 20 px border
    for (px, py) in ((14, 14), (140, 14), (14, 26), (140, 26)):
        c.rect(px, py, px + 6, py + 6, INK)
    c.rect(74, 4, 86, 8, CRIMSON)
    c.rect(76, 5, 84, 7, GOLD)
    return c


def stamp_frame():
    c = Canvas(128, 48)
    c.frame(0, 0, 128, 48, 5, INK)
    c.frame(6, 6, 122, 42, 4, CRIMSON)
    c.frame(12, 12, 116, 36, 1, CRIMSON)
    for (px, py) in ((16, 16), (106, 16), (16, 28), (106, 28)):
        c.rect(px, py, px + 6, py + 4, CRIMSON)
    return c


# ---------------------------------------------------------------- icons


def icon(name):
    c = Canvas(32, 32)
    if name == "ui_icon_hp":
        # blood drop: ink contour, crimson body, hot highlight
        c.disc(16, 20, 9, INK)
        c.tri((16, 2), (23, 14), (9, 14), INK)
        c.disc(16, 20, 6, CRIMSON)
        c.tri((16, 6), (21, 14), (11, 14), CRIMSON)
        c.rect(12, 16, 15, 21, BLOOD_LT)
    elif name == "ui_icon_ammo":
        c.rect(11, 7, 21, 27, INK)
        c.tri((11, 7), (21, 7), (16, 1), INK)
        c.rect(13, 9, 19, 25, BRASS)
        c.tri((13, 9), (19, 9), (16, 4), GOLD)
        c.rect(13, 21, 19, 25, WOOD)
        c.rect(12, 26, 20, 29, INK)
    elif name == "ui_icon_weapon":
        c.rect(3, 12, 29, 19, INK)
        c.rect(5, 14, 26, 17, IRON)
        c.rect(20, 17, 27, 26, INK)
        c.rect(22, 18, 25, 24, WOOD)
        c.rect(6, 8, 13, 12, INK)
        c.rect(7, 9, 12, 11, IRON)
        c.rect(3, 19, 9, 22, BRASS)
    elif name == "ui_icon_molotov":
        c.rect(13, 2, 19, 9, INK)
        c.rect(11, 9, 21, 28, INK)
        c.rect(13, 11, 19, 26, JADE)
        c.rect(14, 13, 17, 20, PAPER)
        c.disc(16, 6, 5, LANTERN)
        c.tri((16, 0), (21, 7), (11, 7), LANTERN)
        c.disc(16, 6, 2, LAMP)
    elif name == "ui_icon_boss":
        c.disc(16, 14, 10, INK)
        c.rect(8, 14, 24, 25, INK)
        c.disc(16, 13, 7, PAPER)
        c.rect(10, 14, 22, 23, PAPER)
        c.rect(11, 11, 15, 16, CRIMSON)
        c.rect(17, 11, 21, 16, CRIMSON)
        c.rect(13, 19, 19, 21, INK)
        for x in (10, 14, 18, 22):
            c.rect(x, 23, x + 3, 27, INK)
    elif name == "ui_icon_clock":
        c.disc(16, 16, 13, INK)
        c.disc(16, 16, 10, PAPER)
        c.rect(15, 8, 17, 17, INK)
        c.rect(16, 15, 24, 17, INK)
        c.rect(15, 5, 17, 8, BRASS)
        c.rect(15, 24, 17, 27, BRASS)
    elif name == "ui_icon_lock":
        c.rect(6, 14, 26, 29, INK)
        c.rect(8, 16, 24, 27, BRASS)
        c.rect(11, 19, 21, 22, GOLD)
        c.frame(6, 14, 26, 29, 2, INK)
        c.ring(16, 13, 8, 4, INK)
        c.ring(16, 13, 5, 2, INK)
        c.rect(14, 21, 18, 25, INK)
    elif name == "ui_icon_check":
        c.line(4, 17, 12, 25, 5, INK)
        c.line(12, 25, 26, 6, 5, INK)
        c.line(7, 18, 13, 24, 2, LAMP)
    elif name == "ui_icon_pause":
        c.rect(8, 5, 14, 27, INK)
        c.rect(18, 5, 24, 27, INK)
        c.rect(9, 6, 12, 25, PAPER)
        c.rect(19, 6, 22, 25, PAPER)
    elif name == "ui_icon_star":
        pts = []
        for i in range(10):
            angle = -pi / 2 + i * pi / 5
            r = 13 if i % 2 == 0 else 6
            pts.append((16 + r * cos(angle), 16 + r * sin(angle)))
        for i in range(10):
            c.tri((16, 16), pts[i], pts[(i + 1) % 10], INK)
        for i in range(10):
            x = 16 + (pts[i][0] - 16) * 0.72
            y = 16 + (pts[i][1] - 16) * 0.72
            pts[i] = (x, y)
        for i in range(10):
            c.tri((16, 16), pts[i], pts[(i + 1) % 10], GOLD)
        c.disc(16, 15, 4, BRASS)
    elif name == "ui_icon_wave":
        c.rect(3, 20, 29, 26, INK)
        c.rect(4, 21, 28, 25, LANTERN)
        c.tri((3, 20), (12, 20), (6, 9), INK)
        c.tri((20, 20), (29, 20), (26, 6), INK)
        c.tri((5, 19), (11, 19), (7, 11), CRIMSON)
        c.tri((21, 19), (27, 19), (25, 9), CRIMSON)
        c.rect(9, 6, 24, 9, PAPER)
    return c


# ---------------------------------------------------------------- brand art


def logo():
    c = Canvas(512, 160)
    # art-deco rays behind the lock-up
    for i in range(9):
        y = 6 + i * 15
        c.rect(6, y, 44 + (i % 3) * 8, y + 2, BRASS)
        c.rect(468 - (i % 3) * 8, y, 506, y + 2, BRASS)
    c.rect(2, 60, 54, 62, CRIMSON)
    c.rect(458, 60, 510, 62, CRIMSON)

    # SHANGHAI: 8 chars, scale 6 -> 272 px, centred
    text_center(c, 256, 12, "SHANGHAI", 6, PAPER, outline=3)
    # divider rules
    c.rect(96, 62, 416, 65, INK)
    c.rect(102, 66, 410, 68, BRASS)
    c.rect(246, 60, 266, 70, CRIMSON)
    c.rect(250, 63, 262, 67, GOLD)
    # NOIR: 4 chars, scale 10 -> 224 px wide, 70 px tall
    text_center(c, 256, 82, "NOIR", 10, PAPER, outline=4)
    # small lantern dots on the rules
    for x in (110, 402):
        c.rect(x, 58, x + 6, 68, LANTERN)
        c.rect(x + 1, 55, x + 5, 58, BRASS)
        c.rect(x + 2, 68, x + 4, 72, GOLD)
    return c


def daycard():
    c = Canvas(640, 360)
    # warm day sky: three flat bands, no gradients (spec 1.2 keeps gradients out of the art)
    c.rect(0, 0, 640, 108, WINDOW)
    c.rect(0, 108, 640, 178, LAMP)
    c.rect(0, 178, 640, 360, PAPER)

    # sun, top left
    c.disc(96, 66, 38, WHITE)
    c.ring(96, 66, 45, 4, BRASS)
    for i in range(10):
        a = i * pi / 5 + 0.15
        c.line(96 + cos(a) * 52, 66 + sin(a) * 52,
               96 + cos(a) * 68, 66 + sin(a) * 68, 3, BRASS)

    # sparse halftone, upper sky only
    for gy in range(16, 104, 20):
        for gx in range(16 + (gy // 20 % 2) * 10, 640, 20):
            c.rect(gx, gy, gx + 3, gy + 3, LAMP)

    # far skyline: low contrast silhouette, sparse warm windows
    far_blocks = [(0, 176, 46), (46, 192, 30), (80, 182, 38), (122, 198, 26),
                  (152, 174, 44), (200, 190, 32), (236, 180, 40), (280, 196, 28),
                  (312, 178, 46), (362, 192, 30), (396, 184, 36), (436, 198, 26),
                  (466, 176, 42), (512, 190, 34), (550, 182, 44), (598, 194, 42)]
    for x0, top, w in far_blocks:
        c.rect(x0, top, x0 + w, 260, SMOKE)
        c.rect(x0, top, x0 + w, top + 3, C["smoke"])
        for wx in range(x0 + 4, x0 + w - 4, 10):
            if (wx + top) % 30 < 10:
                c.rect(wx, top + 12, wx + 3, top + 18, LAMP)

    # left brick block: cornice + two shop windows + vertical jade sign
    c.rect(0, 166, 172, 318, BRICK)
    c.rect(0, 166, 172, 178, BRICK_LT)
    c.rect(0, 178, 172, 182, BRICK_DK)
    for wy in (196, 246):
        c.rect(14, wy, 96, wy + 40, BRICK_DK)
        c.rect(18, wy + 4, 92, wy + 36, WINDOW)
        c.rect(54, wy + 4, 58, wy + 36, BRICK_DK)
    c.rect(112, 190, 158, 306, JADE)
    c.frame(112, 190, 158, 306, 4, INK)
    for i in range(4):
        y = 202 + i * 26
        c.rect(118, y, 152, y + 18, PAPER)
        c.rect(120, y + 2, 150, y + 5, INK)
        c.rect(120, y + 12, 150, y + 15, INK)
    c.rect(0, 306, 172, 318, BRICK_DK)

    # right deco tower: vertical ribs, lit windows
    c.rect(474, 112, 640, 318, PLASTER)
    c.rect(474, 112, 640, 124, BRICK_LT)
    c.rect(474, 124, 640, 130, BRICK)
    for i in range(7):
        x = 486 + i * 22
        c.rect(x, 134, x + 3, 302, BRICK)
    for wy in range(146, 292, 36):
        for i in range(6):
            x = 488 + i * 22
            if (wy + i) % 3:
                c.rect(x, wy, x + 14, wy + 22, WINDOW)
            else:
                c.rect(x, wy, x + 14, wy + 22, IRON)
    c.rect(474, 302, 640, 318, BRICK_DK)

    # centre: jade-and-brass picture-house entrance
    c.rect(214, 132, 432, 318, BRICK_LT)
    c.rect(222, 140, 424, 310, C["sky2"])
    c.rect(222, 140, 424, 146, BRASS)
    c.rect(222, 146, 424, 310, IRON)
    # paired columns
    for x in (222, 262, 374, 414):
        c.rect(x, 146, x + 10, 310, JADE)
        c.rect(x + 2, 146, x + 4, 310, PAPER)
    # chevron frieze
    for i in range(9):
        x = 276 + i * 14
        c.tri((x, 186), (x + 7, 172), (x + 14, 186), BRASS)
    # doorway
    c.rect(286, 206, 360, 310, INK)
    c.rect(290, 210, 356, 310, INK2)
    c.rect(296, 216, 350, 304, LAMP)
    c.rect(300, 220, 346, 300, WINDOW)
    c.rect(302, 222, 344, 298, LAMP)
    # marquee sign over the arch
    c.rect(248, 96, 398, 136, INK)
    c.rect(252, 100, 394, 132, CRIMSON)
    c.rect(258, 106, 388, 126, GOLD)
    c.rect(264, 110, 382, 122, CRIMSON)
    for i in range(11):
        c.rect(268 + i * 10, 114, 272 + i * 10, 118, GOLD)
    # lanterns on both sides of the arch
    for lx in (188, 446):
        c.rect(lx + 11, 118, lx + 15, 150, INK)
        c.disc(lx + 13, 164, 15, LANTERN)
        c.rect(lx - 1, 152, lx + 27, 157, BRASS)
        c.rect(lx - 1, 171, lx + 27, 176, BRASS)
        c.rect(lx + 9, 178, lx + 17, 190, GOLD)
        c.rect(lx + 10, 146, lx + 16, 150, INK)

    # street
    c.rect(0, 318, 640, 360, PAPER2)
    c.rect(0, 318, 640, 322, INK)
    for i in range(7):
        c.rect(18 + i * 92, 332, 70 + i * 92, 338, PAPER)
    for i in range(5):
        c.rect(0, 344 + i * 3, 640, 345 + i * 3, PAPER)

    # month-card calendar plate, bottom right
    c.rect(444, 244, 620, 356, INK)
    c.rect(448, 248, 616, 352, PAPER)
    c.frame(448, 248, 616, 352, 2, BRASS)
    text_center(c, 532, 256, "1937", 4, INK)
    c.rect(458, 290, 606, 292, INK)
    for row in range(3):
        for col in range(5):
            x = 458 + col * 30
            y = 298 + row * 16
            c.rect(x, y, x + 24, y + 12, PAPER2)
            c.rect(x + 2, y + 2, x + 22, y + 10, PAPER)
            if (row * 5 + col) % 4 == 0:
                c.rect(x + 8, y + 4, x + 16, y + 8, CRIMSON)

    # outer frame: ink 2.4 u, brass pin line, corner brackets
    c.frame(0, 0, 640, 360, 8, INK)
    c.frame(9, 9, 631, 351, 2, BRASS)
    for (x0, y0, dx, dy) in ((14, 14, 1, 1), (626, 14, -1, 1), (14, 346, 1, -1), (626, 346, -1, -1)):
        for i in range(4):
            xa = x0 + dx * i * 5
            xb = x0 + dx * (24 - i * 5)
            ya = y0 + dy * i * 5
            c.rect(min(xa, xb), min(ya, ya + 2), max(xa, xb), max(ya + 2, ya + 3), BRASS)
    return c


def menu_photo():
    c = Canvas(192, 128)
    c.rect(0, 0, 192, 128, PAPER)
    # jade cameo, elliptical brass contour
    for y in range(128):
        for x in range(192):
            dx = (x - 96) / 70.0
            dy = (y - 64) / 44.0
            d = dx * dx + dy * dy
            if d <= 1.0:
                c.px(x, y, JADE)
            elif d <= 1.10:
                c.px(x, y, BRASS)
    # hair: bob with two side locks
    c.disc(96, 48, 20, INK)
    c.rect(74, 48, 84, 76, INK)
    c.rect(108, 48, 118, 76, INK)
    # face and jaw
    c.rect(82, 42, 110, 72, SKIN)
    c.tri((82, 68), (110, 68), (96, 80), SKIN)
    c.rect(82, 38, 110, 46, INK)
    # brows, eyes, mouth, blush
    c.rect(85, 50, 92, 52, INK)
    c.rect(100, 50, 107, 52, INK)
    c.rect(87, 56, 91, 59, INK)
    c.rect(101, 56, 105, 59, INK)
    c.rect(94, 65, 100, 67, CRIMSON)
    c.rect(83, 61, 87, 64, SKIN_DK)
    c.rect(105, 61, 109, 64, SKIN_DK)
    # earrings
    c.rect(79, 60, 82, 66, GOLD)
    c.rect(110, 60, 113, 66, GOLD)
    # neck and qipao
    c.rect(90, 74, 102, 82, SKIN_DK)
    c.tri((62, 128), (130, 128), (96, 80), CRIMSON)
    c.rect(62, 116, 130, 128, CRIMSON)
    c.rect(90, 78, 102, 90, INK)
    c.rect(94, 82, 98, 88, GOLD)
    c.line(70, 118, 92, 86, 2, BRASS)
    c.line(122, 118, 100, 86, 2, BRASS)
    # folded fan
    c.tri((120, 88), (170, 78), (150, 122), PAPER)
    c.line(120, 88, 170, 78, 2, INK)
    c.line(120, 88, 150, 122, 2, INK)
    for i in range(4):
        c.line(121, 89, 134 + i * 10, 96 + i * 5, 1, BRASS)
    c.disc(121, 89, 3, BRASS)
    # plum pins
    for (px, py) in ((76, 42), (116, 42)):
        c.disc(px, py, 4, LANTERN)
        c.disc(px, py, 1, GOLD)
    # frame last so nothing bleeds over it
    c.frame(0, 0, 192, 128, 8, INK)
    c.frame(9, 9, 183, 119, 2, BRASS)
    return c


# ---------------------------------------------------------------- assemble


BUILDERS = {
    "ui_panel_paper": panel_paper,
    "ui_panel_ink": panel_ink,
    "ui_btn_idle": lambda: button("idle"),
    "ui_btn_hover": lambda: button("hover"),
    "ui_btn_active": lambda: button("active"),
    "ui_btn_locked": lambda: button("locked"),
    "ui_slot_frame": lambda: slot(False),
    "ui_slot_active": lambda: slot(True),
    "ui_bar_frame": bar_frame,
    "ui_bar_fill_hp": lambda: bar_fill("hp", CRIMSON, BLOOD_LT, BLOOD_DK),
    "ui_bar_fill_gold": lambda: bar_fill("gold", GOLD, LAMP, C["brass"]),
    "ui_bar_fill_jade": lambda: bar_fill("jade", JADE, MOON, C["far"]),
    "ui_boss_frame": boss_frame,
    "ui_stamp_frame": stamp_frame,
    "ui_logo_title": logo,
    "ui_menu_daycard": daycard,
    "ui_menu_photo": menu_photo,
}


def build_icon_loader():
    for name in ICONS:
        BUILDERS[name] = (lambda n: (lambda: icon(n)))(name)


# ---------------------------------------------------------------- previews


def preview_kit(path, entries):
    """Contact sheet: every UI asset on ink, labelled, 4 px = 1 u."""
    cols = 4
    cell_w, cell_h = 200, 150
    rows = (len(entries) + cols - 1) // cols
    c = Canvas(cols * cell_w, rows * cell_h + 40)
    c.rect(0, 0, c.w, c.h, INK)
    text_center(c, c.w // 2, 12, "M9 UI KIT", 4, PAPER)
    for i, (name, _path) in enumerate(entries):
        cx = (i % cols) * cell_w
        cy = 40 + (i // cols) * cell_h
        # canvas rect scaled to fit
        w, h = CANVAS[name]
        scale = min((cell_w - 40) / float(w), (cell_h - 60) / float(h))
        dw, dh = int(w * scale), int(h * scale)
        ox = cx + (cell_w - dw) // 2
        oy = cy + 14 + (cell_h - 60 - dh) // 2
        # checker-ish paper mat so transparent assets are visible
        c.rect(ox - 6, oy - 6, ox + dw + 6, oy + dh + 6, C["ink2"])
        c.rect(ox - 4, oy - 4, ox + dw + 4, oy + dh + 4, PAPER2)
        blit_scaled(c, name, ox, oy, dw, dh)
        text_center(c, cx + cell_w // 2, cy + cell_h - 32, name.replace("ui_", "").upper(), 2, PAPER)
    write_png(path, c)


def blit_scaled(dst, name, x, y, w, h):
    src = BUILDERS[name]()
    for yy in range(h):
        sy = int(yy * src.h / float(h))
        for xx in range(w):
            sx = int(xx * src.w / float(w))
            i = (sy * src.w + sx) * 4
            if src.buf[i + 3]:
                dst.px(x + xx, y + yy, (src.buf[i], src.buf[i + 1], src.buf[i + 2]))


def blit_region(dst, src, x, y, w, h, sx, sy, sw, sh):
    for yy in range(h):
        src_y = sy + int(yy * sh / float(h))
        for xx in range(w):
            src_x = sx + int(xx * sw / float(w))
            i = (src_y * src.w + src_x) * 4
            if src.buf[i + 3]:
                dst.px(x + xx, y + yy, (src.buf[i], src.buf[i + 1], src.buf[i + 2]))


def blit_ui(dst, name, x, y, w, h):
    """9-slice aware blit: borders keep their authored size (border_px / 4 design units)."""
    border = BORDER.get(name)
    if not border:
        blit_scaled(dst, name, x, y, w, h)
        return
    b = max(2, int(round(border / 4.0)))
    if b * 2 >= min(w, h):
        blit_scaled(dst, name, x, y, w, h)
        return
    src = BUILDERS[name]()
    sw, sh = src.w, src.h
    sb = border
    regions = (
        (0, 0, b, b, 0, 0, sb, sb),
        (w - b, 0, b, b, sw - sb, 0, sb, sb),
        (0, h - b, b, b, 0, sh - sb, sb, sb),
        (w - b, h - b, b, b, sw - sb, sh - sb, sb, sb),
        (b, 0, w - 2 * b, b, sb, 0, sw - 2 * sb, sb),
        (b, h - b, w - 2 * b, b, sb, sh - sb, sw - 2 * sb, sb),
        (0, b, b, h - 2 * b, 0, sb, sb, sh - 2 * sb),
        (w - b, b, b, h - 2 * b, sw - sb, sb, sb, sh - 2 * sb),
        (b, b, w - 2 * b, h - 2 * b, sb, sb, sw - 2 * sb, sh - 2 * sb),
    )
    for dx, dy, dw, dh, sx, sy, sww, shh in regions:
        blit_region(dst, src, x + dx, y + dy, dw, dh, sx, sy, sww, shh)


def veil(c, x, y, w, h, amount):
    """Darken a canvas region toward ink (preview only, mimics the in-game 0.55 veil)."""
    for yy in range(y, min(y + h, c.h)):
        for xx in range(x, min(x + w, c.w)):
            i = (yy * c.w + xx) * 4
            if not c.buf[i + 3]:
                continue
            c.buf[i] = int(c.buf[i] * (1 - amount) + INK[0] * amount)
            c.buf[i + 1] = int(c.buf[i + 1] * (1 - amount) + INK[1] * amount)
            c.buf[i + 2] = int(c.buf[i + 2] * (1 - amount) + INK[2] * amount)


def screen_menu():
    c = Canvas(640, 360)
    blit_scaled(c, "ui_menu_daycard", 0, 0, 640, 360)
    veil(c, 0, 0, 640, 360, 0.22)
    blit_scaled(c, "ui_logo_title", 120, 8, 400, 125)
    items = ["START", "CONTINUE", "STAGE SELECT", "QUIT"]
    for i, label in enumerate(items):
        x, y, w, h = 44, 148 + i * 38, 300, 32
        blit_ui(c, "ui_btn_active" if i == 1 else "ui_btn_idle", x, y, w, h)
        draw_small(c, x + 18, y + 9, label, 3, PAPER if i == 1 else INK)
    blit_ui(c, "ui_panel_paper", 364, 148, 232, 170)
    draw_small(c, 412, 166, "CONTINUE", 3, INK)
    c.rect(412, 190, 548, 192, BRASS)
    draw_small(c, 412, 198, "STAGE 2  DOCKS", 2, C["ink2"])
    draw_small(c, 412, 212, "BEST  2:14", 2, C["ink2"])
    blit_scaled(c, "ui_menu_photo", 430, 232, 126, 84)
    draw_small(c, 44, 332, "UP/DOWN SELECT   ENTER CONFIRM   ESC BACK", 2, INK)
    return c


def screen_hud():
    c = Canvas(640, 360)
    c.rect(0, 0, 640, 360, INK)
    c.rect(0, 220, 640, 318, C["sky0"])
    for i in range(9):
        c.rect(10 + i * 74, 190 + (i % 3) * 18, 68 + i * 74, 318, C["sky1"])
    c.rect(0, 318, 640, 360, C["ink2"])
    c.rect(0, 318, 640, 321, INK)

    blit_ui(c, "ui_panel_paper", 12, 12, 244, 64)
    blit_scaled(c, "ui_icon_hp", 20, 17, 16, 16)
    draw_small(c, 40, 19, "P1", 3, INK)
    draw_small(c, 252 - small_width("82/100", 2), 21, "82/100", 2, C["ink2"])
    blit_ui(c, "ui_bar_frame", 20, 35, 228, 11)
    blit_scaled(c, "ui_bar_fill_hp", 24, 37, 170, 7)
    for i in range(3):
        blit_ui(c, "ui_slot_active" if i == 1 else "ui_slot_frame", 20 + i * 54, 48, 50, 16)
        draw_small(c, 42 + i * 54, 52, str(i + 1), 2, PAPER if i == 1 else INK)
    draw_small(c, 190, 52, "MP18   24/96", 2, C["ink2"])

    blit_ui(c, "ui_panel_paper", 384, 12, 244, 46)
    draw_small(c, 398, 19, "STAGE 2   DOCKS   W3/6", 2, INK)
    draw_small(c, 398, 35, "TIME 4:12   FINAL", 2, C["ink2"])

    blit_ui(c, "ui_panel_paper", 236, 90, 168, 26)
    small_center(c, 320, 97, "+6 AMMO", 3, INK)
    blit_ui(c, "ui_stamp_frame", 208, 128, 224, 52)
    small_center(c, 320, 140, "CHECKPOINT", 3, CRIMSON)
    small_center(c, 320, 158, "AMMO RESUPPLIED", 2, C["ink2"])

    blit_ui(c, "ui_boss_frame", 150, 248, 296, 38)
    draw_small(c, 168, 254, "THE DOCKMASTER   PHASE 2", 2, INK)
    blit_ui(c, "ui_bar_frame", 166, 266, 264, 11)
    blit_scaled(c, "ui_bar_fill_hp", 170, 268, 176, 7)

    blit_ui(c, "ui_panel_paper", 12, 296, 320, 52)
    draw_small(c, 24, 304, "A/D RUN   SPACE JUMP   SHIFT DASH", 2, INK)
    draw_small(c, 24, 320, "1/2/3 GUN   R RELOAD   ESC PAUSE", 2, C["ink2"])
    draw_small(c, 24, 334, "F1 HELP   F2 JOIN", 2, C["ink2"])
    return c


def screen_results():
    c = Canvas(640, 360)
    blit_scaled(c, "ui_menu_daycard", 0, 0, 640, 360)
    veil(c, 0, 0, 640, 360, 0.62)
    blit_ui(c, "ui_panel_paper", 80, 34, 480, 292)
    draw_text(c, 120, 50, "STAGE 1 CLEAR", 5, INK)
    c.rect(120, 92, 520, 94, BRASS)
    draw_small(c, 122, 104, "THE ALLEY IS CLEAR", 2, C["ink2"])
    rows = (("TIME", "2:41"), ("KILLS", "37"), ("ACCURACY", "68%"))
    for i, (k, v) in enumerate(rows):
        y = 128 + i * 28
        draw_small(c, 128, y + 4, k, 2, C["ink2"])
        draw_text(c, 252, y - 2, v, 3, INK)
        c.rect(128, y + 20, 340, y + 21, PAPER2)
    blit_ui(c, "ui_stamp_frame", 372, 122, 168, 63)
    small_center(c, 456, 136, "CLEARED", 3, CRIMSON)
    draw_text(c, 420, 154, "2:41", 4, INK)
    blit_ui(c, "ui_btn_active", 190, 224, 260, 36)
    small_center(c, 320, 234, "CONTINUE  STAGE 2", 3, PAPER)
    small_center(c, 320, 278, "ENTER / SPACE / PAD A", 2, C["ink2"])
    small_center(c, 320, 338, "SHANGHAI NOIR   M9 UI   PAPER / MONTH-CARD", 2, PAPER)
    return c


def preview_screens(path, single_dir):
    shots = [("ui_menu_mock", screen_menu()), ("ui_hud_mock", screen_hud()),
             ("ui_results_mock", screen_results())]
    for name, canvas in shots:
        write_png(os.path.join(single_dir, name + ".png"), canvas)
    sheet = Canvas(640, 360 * 3 + 24)
    sheet.rect(0, 0, sheet.w, sheet.h, INK)
    for i, (_, canvas) in enumerate(shots):
        blit_canvas(sheet, canvas, 0, i * 372)
    write_png(path, sheet)


def blit_canvas(dst, src, x, y):
    for yy in range(src.h):
        for xx in range(src.w):
            i = (yy * src.w + xx) * 4
            if src.buf[i + 3]:
                dst.px(x + xx, y + yy, (src.buf[i], src.buf[i + 1], src.buf[i + 2]))


def main():
    build_icon_loader()
    if not os.path.isdir(OUT_DIR):
        os.makedirs(OUT_DIR)
    if not os.path.isdir(PREVIEW_DIR):
        os.makedirs(PREVIEW_DIR)

    names = sorted(CANVAS)
    made = []
    for name in names:
        canvas = BUILDERS[name]()
        expected = CANVAS[name]
        if (canvas.w, canvas.h) != expected:
            raise SystemExit("canvas mismatch for %s: %s != %s" % (name, (canvas.w, canvas.h), expected))
        path = os.path.join(OUT_DIR, name + ".png")
        write_png(path, canvas)
        made.append((name, path))
        print("%-22s %3dx%-3d" % (name, canvas.w, canvas.h))

    preview_kit(os.path.join(PREVIEW_DIR, "ui_kit.png"), made)
    preview_screens(os.path.join(PREVIEW_DIR, "ui_screens.png"), PREVIEW_DIR)
    print("")
    print("%d UI assets -> %s" % (len(made), os.path.relpath(OUT_DIR, ROOT)))
    print("preview -> Docs/ArtPreview/ui_kit.png, Docs/ArtPreview/ui_screens.png")
    print("9-slice borders (px): " + ", ".join("%s=%d" % (k, v) for k, v in sorted(BORDER.items())))


if __name__ == "__main__":
    main()
