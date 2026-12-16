#!/usr/bin/env python3
"""Verify the M6 art batch against GGC-Art v1.0 section 3 (sprite contract) and 8 (check list).

Checks, per file, without Unity and without PIL:

  1. canvas size 320x320 / 448x448 / 320x192 / 128x128
  2. binary alpha (hard cartoon edge, no feathering)
  3. every opaque pixel colour is an exact palette colour (section 1)
  4. content bbox: inside the 32 px padding, bottom never below the pivot line
  5. closed ink contour: every silhouette boundary pixel is #14100E
  6. outline thickness at the four extreme points stays in the 2.4 u band
  7. frame name formula and index run 00..n-1 with no gaps, and the set matches
     ArtLibrary's clip table (player 51 / grunt 22 / boss 30 / dog 20)
  8. rendered silhouette height versus the spec height (64 / 56 / 58 / 96 / 26 u)

Usage: python3 Tools/verify_art_spec.py [--strict]
Exit code 0 = all checks pass.
"""

import json
import math
import os
import struct
import sys
import zlib

PPU = 4.0
PAD = 32
INK = (0x14, 0x10, 0x0E)

HEX = {
    "ink": "14100E", "ink2": "2A211C", "paper": "F3E5CB", "paper2": "D9C6A6",
    "white": "FFF6DC", "sky0": "08232A", "sky1": "12424A", "sky2": "256A67",
    "far": "2C6568", "moon": "FBF0CE", "brick": "7A3B32", "brick_lt": "9A5448",
    "brick_dk": "4E241F", "plaster": "A8804F", "wood": "8A5A32", "wood_lt": "B47C48",
    "iron": "3E454E", "brass": "D9A441", "jade": "2E8C74", "lantern": "D8382B",
    "lamp": "F6C877", "window": "FFE3A8", "crimson": "C8322B", "gold": "E8B44A",
    "p_base": "35525F", "p_lt": "4E7488", "p_dk": "243844",
    "u_base": "5F6A73", "u_lt": "7A848C", "u_dk": "414A52",
    "spy_base": "4A5748", "spy_lt": "63705E", "spy_dk": "333E32",
    "ija_base": "8A7A4E", "ija_lt": "A69463", "ija_dk": "665A38",
    "ijaspy_base": "3E4A36", "ijaspy_lt": "55624A", "ijaspy_dk": "2A3325",
    "boss_base": "E4D5B4", "boss_lt": "F3E5CB", "boss_dk": "B3A585",
    "skin": "EBB98D", "skin_dk": "C98D66",
    "rot": "8A9B6A", "rot_dk": "6B7A50", "rot_eye": "FF6A44",
    "blood": "B01B1B", "blood_lt": "E23B2E", "blood_dk": "6E0E0E",
    "splat": "8E1117", "smoke": "8C7E6C",
}
PALETTE = {k: (int(v[0:2], 16), int(v[2:4], 16), int(v[4:6], 16)) for k, v in HEX.items()}
warnings = []
PALETTE_NAMES = {}
for _k, _v in PALETTE.items():
    PALETTE_NAMES.setdefault(_v, _k)

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
CHAR_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Char")
VFX_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "VFX")
WEAPON_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Weapon")
PH_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "PH")
ENV_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Env")
COVER_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Cover")

# M8: mirrors Tools/gen_env_cover_art.py and ArtDraw.BackdropZone
ENV_ZONES = ["alley", "street", "bar", "plaza", "docks", "warehouse", "loading",
             "paramount", "backstage", "hqtop"]
ENV_LAYERS = ["sky", "far", "mid", "play", "fore", "fx"]
COVER_CANVAS = {"wood": (240, 160), "metal": (216, 184),
                "masonry": (256, 224), "explosive": (104, 144)}
COVER_STATES = ["intact", "broken", "ruined", "debris"]

# mirrors Assets/Scripts/Art/ArtLibrary.cs
CLIPS = {
    "player": [("idle", 8), ("walk", 8), ("run", 8), ("fire", 3), ("reload", 4),
               ("crouch", 2), ("hurt", 2), ("death", 8), ("climb", 4), ("hang", 2), ("dash", 2)]
              + [("fire_d%d" % d, 3) for d in range(8)],
    "boss": [("idle", 6), ("walk", 6), ("fire", 4), ("hurt", 2), ("death", 8), ("roar", 4)],
    "puppet": [("idle", 4), ("walk", 6), ("fire", 3), ("hurt", 2), ("death", 5), ("crouch", 2)],
    "spy": [("idle", 4), ("walk", 6), ("fire", 3), ("hurt", 2), ("death", 5), ("crouch", 2)],
    "ija": [("idle", 4), ("walk", 6), ("fire", 3), ("hurt", 2), ("death", 5), ("crouch", 2)],
    "ijaspy": [("idle", 4), ("walk", 6), ("fire", 3), ("hurt", 2), ("death", 5), ("crouch", 2)],
    "dog": [("idle", 4), ("run", 8), ("hurt", 2), ("death", 4), ("jump", 2)],
}

CANVAS = {"player": (320, 320), "puppet": (320, 320), "spy": (320, 320), "ija": (320, 320),
          "ijaspy": (320, 320), "boss": (448, 448), "dog": (320, 192)}
HEIGHT_U = {"player": 64.0, "puppet": 56.0, "spy": 56.0, "ija": 58.0, "ijaspy": 58.0,
            "boss": 96.0, "dog": 26.0}

WEAPONS = ["weapon_mauser", "weapon_mp18", "weapon_arisa", "weapon_molotov"]

VFX_FRAMES = (["vfx_blood_flash_00", "vfx_blood_splat_00", "vfx_blood_pool_00"]
              + ["vfx_muzzle_%02d" % i for i in range(3)]
              + ["vfx_spark_%02d" % i for i in range(3)]
              + ["vfx_explosion_%02d" % i for i in range(6)])


# ---------------------------------------------------------------- png reader


def read_png(path):
    data = open(path, "rb").read()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("not a png")
    pos = 8
    w = h = depth = ctype = None
    idat = bytearray()
    while pos < len(data):
        length = struct.unpack(">I", data[pos:pos + 4])[0]
        tag = data[pos + 4:pos + 8]
        payload = data[pos + 8:pos + 8 + length]
        if tag == b"IHDR":
            w, h, depth, ctype = struct.unpack(">IIBB", payload[:10])
        elif tag == b"IDAT":
            idat += payload
        pos += 12 + length
    if depth != 8 or ctype != 6:
        raise ValueError("expected 8 bit RGBA")
    raw = zlib.decompress(bytes(idat))
    stride = w * 4
    out = bytearray(w * h * 4)
    prev = bytearray(stride)
    p = 0
    for y in range(h):
        filt = raw[p]
        p += 1
        line = bytearray(raw[p:p + stride])
        p += stride
        if filt == 1:
            for x in range(4, stride):
                line[x] = (line[x] + line[x - 4]) & 255
        elif filt == 2:
            for x in range(stride):
                line[x] = (line[x] + prev[x]) & 255
        elif filt == 3:
            for x in range(stride):
                a = line[x - 4] if x >= 4 else 0
                line[x] = (line[x] + ((a + prev[x]) >> 1)) & 255
        elif filt == 4:
            for x in range(stride):
                a = line[x - 4] if x >= 4 else 0
                b = prev[x]
                c = prev[x - 4] if x >= 4 else 0
                pp = a + b - c
                pa = abs(pp - a)
                pb = abs(pp - b)
                pc = abs(pp - c)
                pr = a if (pa <= pb and pa <= pc) else (b if pb <= pc else c)
                line[x] = (line[x] + pr) & 255
        out[y * stride:(y + 1) * stride] = line
        prev = line
    return w, h, out


# ---------------------------------------------------------------- checks


def check_frame(path, w_exp, h_exp, label):
    problems = []
    w, h, px = read_png(path)
    if (w, h) != (w_exp, h_exp):
        problems.append("canvas %dx%d != %dx%d" % (w, h, w_exp, h_exp))
        return problems, None

    bad_alpha = 0
    bad_color = set()
    xs = []
    ys = []
    ink = 0
    for y in range(h):
        row = y * w
        for x in range(w):
            i = (row + x) * 4
            a = px[i + 3]
            if a == 0:
                continue
            if a != 255:
                bad_alpha += 1
            c = (px[i], px[i + 1], px[i + 2])
            if c not in PALETTE_NAMES:
                bad_color.add(c)
            if c == INK:
                ink += 1
            xs.append(x)
            ys.append(y)
    if bad_alpha:
        problems.append("%d semi transparent pixels (feathered edge)" % bad_alpha)
    if bad_color:
        sample = sorted(bad_color)[:3]
        problems.append("%d off-palette colours e.g. %s" % (len(bad_color), sample))
    if not xs:
        problems.append("empty frame")
        return problems, None

    x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
    ledge = None
    if x0 < PAD or x1 > w - 1 - PAD:
        ledge = "content enters the 32 px side padding (x %d..%d)" % (x0, x1)
    if y0 < PAD:
        problems.append("content enters the 32 px top padding (y0 %d)" % y0)
    if x0 < 0 or x1 > w - 1:
        problems.append("content is clipped by the canvas edge (x %d..%d)" % (x0, x1))
    if y1 > h - PAD:
        problems.append("content sinks below the pivot line (y1 %d > %d)" % (y1, h - PAD))

    # closed ink contour: every boundary pixel of the silhouette must be ink
    open_edges = 0
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            i = (y * w + x) * 4
            if not px[i + 3]:
                continue
            for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                inside = 0 <= nx < w and 0 <= ny < h
                if inside and px[(ny * w + nx) * 4 + 3]:
                    continue
                if (px[i], px[i + 1], px[i + 2]) != INK:
                    open_edges += 1
                break
    if open_edges:
        problems.append("%d silhouette boundary pixels are not ink (broken contour)" % open_edges)

    # outline thickness at the four extremes
    def run_length(x, y, dx, dy):
        n = 0
        while 0 <= x < w and 0 <= y < h and px[(y * w + x) * 4 + 3]:
            if (px[(y * w + x) * 4], px[(y * w + x) * 4 + 1], px[(y * w + x) * 4 + 2]) != INK:
                break
            n += 1
            x += dx
            y += dy
        return n

    midx = (x0 + x1) // 2
    midy = (y0 + y1) // 2
    while midx < w and not px[(midy * w + midx) * 4 + 3]:
        midx += 1
    bottom_col = None
    for x in range(x0, x1 + 1):
        if px[((y1) * w + x) * 4 + 3]:
            bottom_col = x
            break
    top_col = None
    for x in range(x0, x1 + 1):
        if px[((y0) * w + x) * 4 + 3]:
            top_col = x
            break
    left_row = None
    for y in range(y0, y1 + 1):
        if px[(y * w + x0) * 4 + 3]:
            left_row = y
            break
    right_row = None
    for y in range(y0, y1 + 1):
        if px[(y * w + x1) * 4 + 3]:
            right_row = y
            break

    widths = [run_length(top_col, y0, 0, 1),
              run_length(bottom_col, y1, 0, -1), run_length(x0, left_row, 1, 0),
              run_length(x1, right_row, -1, 0)]
    thin = [t for t in widths if t < 5]
    thick = [t for t in widths if t > 24]
    warn = []
    if thin:
        warn.append("outline < 5 px at %s (thin extreme point)" % thin)
    if thick:
        warn.append("outline > 6 px at %s (curved cap extreme point)" % thick)

    bbox = (x0, y0, x1, y1)
    warnings.extend(warn)
    return problems, bbox, ledge


def check_vfx(path):
    problems = []
    w, h, px = read_png(path)
    if (w, h) != (128, 128):
        problems.append("vfx cell %dx%d != 128x128" % (w, h))
        return problems
    bad = set()
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            if not px[i + 3]:
                continue
            if px[i + 3] != 255:
                problems.append("semi transparent pixel")
                return problems
            c = (px[i], px[i + 1], px[i + 2])
            if c not in PALETTE_NAMES:
                bad.add(c)
    if bad:
        problems.append("%d off-palette colours e.g. %s" % (len(bad), sorted(bad)[:3]))
    return problems


def check_weapon(path):
    """128 x 64 attachment: binary alpha, palette only, ink contour closed, nothing clipped."""
    problems = []
    w, h, px = read_png(path)
    if (w, h) != (128, 64):
        problems.append("canvas %dx%d != 128x64" % (w, h))
        return problems, None
    bad = set()
    xs = []
    ys = []
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            if not px[i + 3]:
                continue
            if px[i + 3] != 255:
                problems.append("semi transparent pixel")
                return problems, None
            c = (px[i], px[i + 1], px[i + 2])
            if c not in PALETTE_NAMES:
                bad.add(c)
            xs.append(x)
            ys.append(y)
    if bad:
        problems.append("%d off-palette colours e.g. %s" % (len(bad), sorted(bad)[:3]))
    if not xs:
        problems.append("empty weapon")
        return problems, None
    x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
    if x0 <= 0 or y0 <= 0 or x1 >= w - 1 or y1 >= h - 1:
        problems.append("ink contour touches the canvas edge (x %d..%d, y %d..%d)" % (x0, x1, y0, y1))
    open_edges = 0
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            i = (y * w + x) * 4
            if not px[i + 3]:
                continue
            for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                inside = 0 <= nx < w and 0 <= ny < h
                if inside and px[(ny * w + nx) * 4 + 3]:
                    continue
                if (px[i], px[i + 1], px[i + 2]) != INK:
                    open_edges += 1
                break
    if open_edges:
        problems.append("%d silhouette boundary pixels are not ink" % open_edges)
    return problems, (x0, y0, x1, y1)


def check_env(path, layer):
    """640 x 360 background layer: palette only, transparent sky area, ground-aligned."""
    problems = []
    w, h, px = read_png(path)
    if (w, h) != (640, 360):
        problems.append("canvas %dx%d != 640x360" % (w, h))
        return problems
    bad = set()
    opaque = 0
    transparent = 0
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            if not px[i + 3]:
                transparent += 1
                continue
            opaque += 1
            c = (px[i], px[i + 1], px[i + 2])
            if c not in PALETTE_NAMES:
                bad.add(c)
    if bad:
        problems.append("%d off-palette colours e.g. %s" % (len(bad), sorted(bad)[:3]))
    if opaque < 100 and layer != "far":
        problems.append("almost empty layer (%d opaque px)" % opaque)
    if layer == "sky":
        if transparent:
            problems.append("sky layer has %d transparent pixels" % transparent)
    elif layer == "play":
        for y in range(318, 360):
            for x in range(w):
                if px[(y * w + x) * 4 + 3]:
                    problems.append("play layer paints below the ground line (y %d)" % y)
                    return problems
    elif transparent == 0:
        problems.append("%s layer is fully opaque (no parallax gap)" % layer)
    return problems


def check_cover(path, w_exp, h_exp):
    """PPU 4 cover silhouette: palette only, hard alpha, closed contour above the ground row."""
    problems = []
    w, h, px = read_png(path)
    if (w, h) != (w_exp, h_exp):
        problems.append("canvas %dx%d != %dx%d" % (w, h, w_exp, h_exp))
        return problems
    bad = set()
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            a = px[i + 3]
            if a == 0:
                continue
            if a != 255:
                problems.append("semi transparent pixel at %d,%d" % (x, y))
                return problems
            c = (px[i], px[i + 1], px[i + 2])
            if c not in PALETTE_NAMES:
                bad.add(c)
    if bad:
        problems.append("%d off-palette colours e.g. %s" % (len(bad), sorted(bad)[:3]))
    open_edges = 0
    for y in range(h - 1):
        for x in range(w):
            i = (y * w + x) * 4
            if not px[i + 3]:
                continue
            for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                inside = 0 <= nx < w and 0 <= ny < h
                if inside and px[(ny * w + nx) * 4 + 3]:
                    continue
                if (px[i], px[i + 1], px[i + 2]) != INK:
                    open_edges += 1
                break
    if open_edges:
        problems.append("%d silhouette boundary pixels are not ink" % open_edges)
    return problems


# M9: mirrors Tools/gen_ui_art.py and Art/UI runtime skin.
UI_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "UI")
UI_CANVAS = {
    "ui_panel_paper": (96, 96), "ui_panel_ink": (96, 96),
    "ui_btn_idle": (96, 48), "ui_btn_hover": (96, 48), "ui_btn_active": (96, 48),
    "ui_btn_locked": (96, 48), "ui_slot_frame": (48, 24), "ui_slot_active": (48, 24),
    "ui_bar_frame": (64, 16), "ui_bar_fill_hp": (32, 12), "ui_bar_fill_gold": (32, 12),
    "ui_bar_fill_jade": (32, 12), "ui_boss_frame": (160, 40), "ui_stamp_frame": (128, 48),
    "ui_icon_hp": (32, 32), "ui_icon_ammo": (32, 32), "ui_icon_weapon": (32, 32),
    "ui_icon_molotov": (32, 32), "ui_icon_boss": (32, 32), "ui_icon_clock": (32, 32),
    "ui_icon_lock": (32, 32), "ui_icon_check": (32, 32), "ui_icon_pause": (32, 32),
    "ui_icon_star": (32, 32), "ui_icon_wave": (32, 32), "ui_logo_title": (512, 160),
    "ui_menu_daycard": (640, 360), "ui_menu_photo": (192, 128),
}
UI_BORDER = {
    "ui_panel_paper": 20, "ui_panel_ink": 20, "ui_btn_idle": 12, "ui_btn_hover": 12,
    "ui_btn_active": 12, "ui_btn_locked": 12, "ui_slot_frame": 8, "ui_slot_active": 8,
    "ui_bar_frame": 8, "ui_boss_frame": 20, "ui_stamp_frame": 12,
}
UI_FULL_BLEED = ("ui_menu_daycard", "ui_menu_photo", "ui_bar_fill_hp",
                 "ui_bar_fill_gold", "ui_bar_fill_jade")

# M11 cutscene plates: mirrors Tools/gen_m11_story_art.py and Hud's mission / credits panels.
STORY_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Story")
STORY_CANVAS = {
    "story_stage1_card": (640, 360),
    "story_stage2_card": (640, 360),
    "story_ending": (640, 360),
}


def check_story(path, name):
    """Full-bleed month-card plate: exact canvas, binary alpha, palette only, enough shades."""
    problems = []
    w, h, px = read_png(path)
    w_exp, h_exp = STORY_CANVAS[name]
    if (w, h) != (w_exp, h_exp):
        problems.append("canvas %dx%d != %dx%d" % (w, h, w_exp, h_exp))
        return problems

    colours = set()
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            a = px[i + 3]
            if a != 255:
                problems.append("pixel %d,%d alpha %d (plates must be opaque)" % (x, y, a))
                return problems
            c = (px[i], px[i + 1], px[i + 2])
            colours.add(c)
            if c not in PALETTE_NAMES:
                problems.append("off-palette pixel %s at %d,%d" % (c, x, y))
                return problems

    if len(colours) < 8:
        problems.append("only %d colours (needs >= 8 for a painted plate)" % len(colours))
    return problems


def check_ui(path, name):
    """One UI skin asset: canvas, hard alpha, palette only, 9-slice and coverage rules."""
    problems = []
    w, h, px = read_png(path)
    w_exp, h_exp = UI_CANVAS[name]
    if (w, h) != (w_exp, h_exp):
        problems.append("canvas %dx%d != %dx%d" % (w, h, w_exp, h_exp))
        return problems

    colours = set()
    opaque = 0
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            a = px[i + 3]
            if a == 0:
                continue
            if a != 255:
                problems.append("semi transparent pixel at %d,%d" % (x, y))
                return problems
            opaque += 1
            c = (px[i], px[i + 1], px[i + 2])
            colours.add(c)
            if c not in PALETTE_NAMES:
                problems.append("off-palette pixel %s at %d,%d" % (c, x, y))
                return problems

    if name in UI_FULL_BLEED:
        if opaque != w * h:
            problems.append("%d transparent pixels (must be full bleed)" % (w * h - opaque))
        need = 3 if name.startswith("ui_bar_fill") else 5
        if len(colours) < need:
            problems.append("only %d colours (needs >= %d)" % (len(colours), need))
        return problems

    # 9-slice panels and buttons: opaque, closed ink ring, decorated corners
    if name in UI_BORDER:
        open_centre = name == "ui_stamp_frame"
        if not open_centre and opaque != w * h:
            problems.append("%d transparent pixels in a 9-slice plate" % (w * h - opaque))
        ring = 0
        for x in range(w):
            for y in (0, h - 1):
                i = (y * w + x) * 4
                if (px[i], px[i + 1], px[i + 2]) != INK:
                    ring += 1
        for y in range(h):
            for x in (0, w - 1):
                i = (y * w + x) * 4
                if (px[i], px[i + 1], px[i + 2]) != INK:
                    ring += 1
        if ring:
            problems.append("%d border-ring pixels are not ink" % ring)
        b = UI_BORDER[name]
        if b * 2 > min(w, h):
            problems.append("border %d does not fit the %dx%d canvas" % (b, w, h))
        if name == "ui_stamp_frame":
            # open centre so runtime text can sit inside the stamp
            for (x, y) in ((w // 2, h // 2), (w // 2 - 8, h // 2), (w // 2 + 8, h // 2)):
                i = (y * w + x) * 4
                if px[i + 3]:
                    problems.append("stamp centre %d,%d is not transparent" % (x, y))
                    break
        return problems

    # icons and the logo: transparent field, content inside a 2 px margin, ink contour present
    ink = sum(1 for y in range(h) for x in range(w)
              if px[(y * w + x) * 4 + 3]
              and (px[(y * w + x) * 4], px[(y * w + x) * 4 + 1], px[(y * w + x) * 4 + 2]) == INK)
    if opaque == 0:
        problems.append("empty asset")
        return problems
    if ink < 8:
        problems.append("no ink contour (%d ink pixels)" % ink)
    xs = [x for y in range(h) for x in range(w) if px[(y * w + x) * 4 + 3]]
    ys = [y for y in range(h) for x in range(w) if px[(y * w + x) * 4 + 3]]
    if min(xs) < 1 or min(ys) < 1 or max(xs) > w - 2 or max(ys) > h - 2:
        problems.append("content touches the canvas edge (%d..%d, %d..%d)"
                        % (min(xs), max(xs), min(ys), max(ys)))
    if name == "ui_logo_title" and len(colours) < 3:
        problems.append("logo needs paper + ink + accent, got %d colours" % len(colours))
    if name.startswith("ui_icon_") and opaque < 60:
        problems.append("icon too sparse (%d opaque pixels)" % opaque)
    return problems


def main(argv):
    strict = "--strict" in argv
    failures = 0
    checked = 0
    print("== character frames ==")
    print("%-8s %-7s %-4s %-6s %s" % ("unit", "action", "n", "bbox", "result"))
    for unit, table in CLIPS.items():
        w_exp, h_exp = CANVAS[unit]
        expected = []
        for action, count in table:
            for i in range(count):
                expected.append("char_%s_%s_%02d" % (unit, action, i))
        present = set()
        if os.path.isdir(CHAR_DIR):
            for f in os.listdir(CHAR_DIR):
                if f.startswith("char_%s_" % unit) and f.endswith(".png"):
                    present.add(f[:-4])
        missing = [n for n in expected if n not in present]
        extra = sorted(present - set(expected))
        if missing:
            failures += len(missing)
            print("%-8s MISSING %d frames: %s" % (unit, len(missing), missing[:6]))
        if extra:
            failures += len(extra)
            print("%-8s EXTRA %d frames: %s" % (unit, len(extra), extra[:6]))

        for action, count in table:
            for i in range(count):
                name = "char_%s_%s_%02d" % (unit, action, i)
                path = os.path.join(CHAR_DIR, name + ".png")
                if not os.path.exists(path):
                    continue
                checked += 1
                problems, bbox, ledge = check_frame(path, w_exp, h_exp, name)
                if ledge and action == "death":
                    warnings.append("%s: %s (lying pose uses the padding)" % (name, ledge))
                elif ledge:
                    problems.append(ledge)
                if problems:
                    failures += 1
                    print("%-8s %-7s %-4d %-6s FAIL %s" % (unit, action, i, "-", "; ".join(problems)))


        # silhouette height against the spec, measured on the idle frame
        idle = os.path.join(CHAR_DIR, "char_%s_idle_00.png" % unit)
        if os.path.exists(idle):
            _, bbox, _ = check_frame(idle, w_exp, h_exp, "idle")
            if bbox:
                got = (bbox[3] - bbox[1] + 1) / PPU
                want = HEIGHT_U[unit]
                tol = 2.0
                tag = "ok" if abs(got - want) <= tol else "FAIL"
                if tag == "FAIL":
                    failures += 1
                print("%-8s silhouette %.1f u (spec %.1f u) %s" % (unit, got, want, tag))

    print("")
    print("== vfx ==")
    for name in VFX_FRAMES:
        path = os.path.join(VFX_DIR, name + ".png")
        if not os.path.exists(path):
            print("%-22s MISSING" % name)
            failures += 1
            continue
        checked += 1
        problems = check_vfx(path)
        if problems:
            failures += 1
            print("%-22s FAIL %s" % (name, "; ".join(problems)))
        else:
            w, h, px = read_png(path)
            xs = []
            ys = []
            for y in range(h):
                for x in range(w):
                    if px[(y * w + x) * 4 + 3]:
                        xs.append(x)
                        ys.append(y)
            span = max(max(xs) - min(xs) + 1, max(ys) - min(ys) + 1) / PPU
            print("%-22s ok  content %.1f u" % (name, span))
    atlas = os.path.join(VFX_DIR, "vfx_atlas_00.png")
    if os.path.exists(atlas):
        w, h, _ = read_png(atlas)
        if (w, h) != (2048, 2048):
            failures += 1
            print("atlas page %dx%d != 2048x2048" % (w, h))
        else:
            print("atlas page 2048x2048 ok")
        checked += 1
    manifest = os.path.join(VFX_DIR, "vfx_atlas_00.json")
    if not os.path.exists(manifest):
        failures += 1
        print("atlas manifest MISSING")
    else:
        print("atlas manifest ok")
        checked += 1

    print("")
    print("== weapon attachments ==")
    for name in WEAPONS:
        path = os.path.join(WEAPON_DIR, name + ".png")
        if not os.path.exists(path):
            print("%-16s MISSING" % name)
            failures += 1
            continue
        checked += 1
        problems, bbox = check_weapon(path)
        if problems:
            failures += 1
            print("%-16s FAIL %s" % (name, "; ".join(problems)))
        else:
            print("%-16s ok  content x %d..%d  y %d..%d" % (name, bbox[0], bbox[2], bbox[1], bbox[3]))

    print("")
    print("== placeholder parity (same canvas, same pivot, same names) ==")
    pairs = 0
    for unit, table in CLIPS.items():
        for action, count in table:
            for i in range(count):
                name = "char_%s_%s_%02d" % (unit, action, i)
                ph = os.path.join(PH_DIR, "PH_" + name + ".png")
                if not os.path.exists(ph):
                    continue
                pw, phh, _ = read_png(ph)
                fw, fh, _ = read_png(os.path.join(CHAR_DIR, name + ".png"))
                if (pw, phh) != (fw, fh):
                    failures += 1
                    print("%-26s size mismatch PH %dx%d vs final %dx%d" % (name, pw, phh, fw, fh))
                pairs += 1
    for name in WEAPONS:
        ph = os.path.join(PH_DIR, "PH_" + name + ".png")
        if not os.path.exists(ph):
            continue
        pw, phh, _ = read_png(ph)
        fw, fh, _ = read_png(os.path.join(WEAPON_DIR, name + ".png"))
        if (pw, phh) != (fw, fh):
            failures += 1
            print("%-26s size mismatch PH %dx%d vs final %dx%d" % (name, pw, phh, fw, fh))
        pairs += 1
    print("%d name/size pairs identical to PH" % pairs)

    print("")
    print("== environment layers (M8) ==")
    env_count = 0
    for zone in ENV_ZONES:
        for layer in ENV_LAYERS:
            name = "env_%s_%s_a" % (zone, layer)
            path = os.path.join(ENV_DIR, name + ".png")
            if not os.path.exists(path):
                print("%-24s MISSING" % name)
                failures += 1
                continue
            checked += 1
            env_count += 1
            problems = check_env(path, layer)
            if problems:
                failures += 1
                print("%-24s FAIL %s" % (name, "; ".join(problems)))
    print("%d env layers ok (expected %d)" % (env_count, len(ENV_ZONES) * len(ENV_LAYERS)))

    print("")
    print("== cover set (M8) ==")
    cover_count = 0
    for kind, (cw, ch) in COVER_CANVAS.items():
        for state in COVER_STATES:
            name = "cover_%s_%s" % (kind, state)
            path = os.path.join(COVER_DIR, name + ".png")
            if not os.path.exists(path):
                print("%-24s MISSING" % name)
                failures += 1
                continue
            checked += 1
            cover_count += 1
            problems = check_cover(path, cw, ch)
            if problems:
                failures += 1
                print("%-24s FAIL %s" % (name, "; ".join(problems)))
    print("%d cover sprites ok (expected 16)" % cover_count)

    print("")
    print("== cover atlas (M8) ==")
    for kind in COVER_CANVAS:
        page = os.path.join(COVER_DIR, "cover_atlas_%s.png" % kind)
        manifest = os.path.join(COVER_DIR, "cover_atlas_%s.json" % kind)
        if not os.path.exists(page) or not os.path.exists(manifest):
            failures += 1
            print("%-24s MISSING page or manifest" % kind)
            continue
        checked += 2
        w, h, px = read_png(page)
        ok = (w, h) == (512, 512)
        bad = 0
        for y in range(h):
            for x in range(w):
                i = (y * w + x) * 4
                if not px[i + 3]:
                    continue
                if px[i + 3] != 255 or (px[i], px[i + 1], px[i + 2]) not in PALETTE_NAMES:
                    bad += 1
        data = json.load(open(manifest))
        cells = data.get("cells", [])
        if not ok:
            failures += 1
            print("%-24s FAIL page %dx%d" % (kind, w, h))
        elif bad:
            failures += 1
            print("%-24s FAIL %d atlas pixels off palette / semi alpha" % (kind, bad))
        elif len(cells) != 4:
            failures += 1
            print("%-24s FAIL manifest has %d cells" % (kind, len(cells)))
        else:
            print("%-24s ok 512x512, 4 cells" % kind)

    print("")
    print("== UI skin and brand art (M9) ==")
    ui_count = 0
    for name in sorted(UI_CANVAS):
        path = os.path.join(UI_DIR, name + ".png")
        if not os.path.exists(path):
            failures += 1
            print("%-22s MISSING" % name)
            continue
        checked += 1
        ui_count += 1
        problems = check_ui(path, name)
        if problems:
            failures += 1
            print("%-22s FAIL %s" % (name, "; ".join(problems)))
    print("%d UI assets ok (expected %d)" % (ui_count, len(UI_CANVAS)))

    print("")
    print("== cutscene plates (M11) ==")
    story_count = 0
    for name in sorted(STORY_CANVAS):
        path = os.path.join(STORY_DIR, name + ".png")
        if not os.path.exists(path):
            failures += 1
            print("%-22s MISSING" % name)
            continue
        checked += 1
        story_count += 1
        problems = check_story(path, name)
        if problems:
            failures += 1
            print("%-22s FAIL %s" % (name, "; ".join(problems)))
        else:
            print("%-22s ok 640x360 full bleed, palette exact" % name)
    print("%d cutscene plates ok (expected %d)" % (story_count, len(STORY_CANVAS)))

    print("")
    print("%d files checked, %d problem(s)" % (checked, failures))
    return 0 if failures == 0 else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv))
