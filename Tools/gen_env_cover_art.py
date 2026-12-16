#!/usr/bin/env python3
"""M8 environment / cover art generator (GGC-Art v1.0).

Produces the P2-1 zone backgrounds and the P1-6 cover set, using the same "flat palette +
hard ink contour" rules as Tools/gen_final_art.py, but authored at 1 px = 1 design unit for
the environment (640 x 360 canvas, ground line at design y = 318) and at PPU 4 for the
128-256 px cover sheets.

Outputs
  Assets/Resources/Art/Env/env_{zone}_{layer}_a.png   640 x 360
      layer in {sky, far, mid, play, fore, fx}
      zone in alley street bar plaza docks warehouse loading paramount backstage hqtop
  Assets/Resources/Art/Cover/cover_{kind}_{state}.png
      kind in wood metal masonry explosive
      state in intact broken ruined debris
  Assets/Resources/Art/Cover/cover_atlas_{kind}.png    512 x 512, four 256 px cells
  Assets/Resources/Art/Cover/cover_atlas_{kind}.json   cell rect / pivot / source manifest
  Docs/ArtPreview/env_zones.png                        contact sheet (no Unity needed)
  Docs/ArtPreview/cover_states.png                     cover contact sheet

No PIL / numpy in the build image: this file carries its own scanline rasteriser.

Usage
  python3 Tools/gen_env_cover_art.py            # env + cover + previews
  python3 Tools/gen_env_cover_art.py env        # env only
  python3 Tools/gen_env_cover_art.py cover      # cover only
"""

import json
import math
import os
import struct
import sys
import zlib

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
ENV_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Env")
COVER_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Cover")
PREVIEW_DIR = os.path.join(ROOT, "Docs", "ArtPreview")

W = 640
H = 360
GROUND = 318

# ---------------------------------------------------------------- palette
HEX = {
    "ink": "14100E", "ink2": "2A211C", "paper": "F3E5CB", "paper2": "D9C6A6",
    "white": "FFF6DC",
    "sky0": "08232A", "sky1": "12424A", "sky2": "256A67", "far": "2C6568", "moon": "FBF0CE",
    "brick": "7A3B32", "brick_lt": "9A5448", "brick_dk": "4E241F", "plaster": "A8804F",
    "wood": "8A5A32", "wood_lt": "B47C48", "iron": "3E454E", "brass": "D9A441",
    "jade": "2E8C74", "lantern": "D8382B",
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
C = {k: (int(v[0:2], 16), int(v[2:4], 16), int(v[4:6], 16)) for k, v in HEX.items()}
INK = C["ink"]


def alpha(color, a):
    return (color[0], color[1], color[2], a)


# three tones per material, all of them exact palette tokens (spec 2.2 "3 阶")
TONE = {
    "brick": (C["brick_lt"], C["brick"], C["brick_dk"]),
    "plaster": (C["paper2"], C["plaster"], C["brick"]),
    "wood": (C["wood_lt"], C["wood"], C["brick_dk"]),
    "iron": (C["u_lt"], C["iron"], C["ink2"]),
    "jade": (C["rot"], C["jade"], C["spy_dk"]),
    "brass": (C["lamp"], C["brass"], C["gold"]),
    "stone": (C["paper2"], C["u_base"], C["ink2"]),
    "lantern": (C["lantern"], C["crimson"], C["blood_dk"]),
    "glass": (C["window"], C["lamp"], C["sky1"]),
}

ZONES = [
    "alley", "street", "bar", "plaza",
    "docks", "warehouse", "loading",
    "paramount", "backstage", "hqtop",
]

LAYERS = ["sky", "far", "mid", "play", "fore", "fx"]

ZONE_LABEL = {
    "alley": "S1 ALLEY", "street": "S1 STREET", "bar": "S1 BAR", "plaza": "S1 PLAZA",
    "docks": "S2 DOCKS", "warehouse": "S2 WAREHOUSE", "loading": "S2 LOADING",
    "paramount": "S3 PARAMOUNT", "backstage": "S3 BACKSTAGE", "hqtop": "S3 HQ TOP",
}


# ---------------------------------------------------------------- rasteriser
class Pic(object):
    def __init__(self, w, h):
        self.w = w
        self.h = h
        self.buf = bytearray(w * h * 4)

    # -- pixels --------------------------------------------------------
    def px(self, x, y, color):
        if x < 0 or y < 0 or x >= self.w or y >= self.h:
            return
        i = (y * self.w + x) * 4
        a = color[3] if len(color) > 3 else 255
        if a == 0:
            return
        self.buf[i] = color[0]
        self.buf[i + 1] = color[1]
        self.buf[i + 2] = color[2]
        self.buf[i + 3] = a

    def get(self, x, y):
        i = (y * self.w + x) * 4
        return self.buf[i], self.buf[i + 1], self.buf[i + 2], self.buf[i + 3]

    def clear_rect(self, x0, y0, x1, y1):
        x0 = max(0, int(math.floor(x0)))
        y0 = max(0, int(math.floor(y0)))
        x1 = min(self.w, int(math.ceil(x1)))
        y1 = min(self.h, int(math.ceil(y1)))
        for y in range(y0, y1):
            i = (y * self.w + x0) * 4
            self.buf[i:i + (x1 - x0) * 4] = b"\x00" * ((x1 - x0) * 4)

    def clear_arch(self, x0, y0, x1, y1):
        self.clear_rect(x0, y0, x1, y1)
        r = (x1 - x0) * 0.5
        cx = x0 + r
        y = int(y0)
        while y >= 0:
            dy = (y0 - y) / r if r > 0 else 2.0
            if dy > 1.0:
                break
            hw = r * math.sqrt(max(0.0, 1.0 - dy * dy))
            self.clear_rect(cx - hw, y, cx + hw, y + 1)
            y -= 1

    def clear_poly(self, pts):
        n = len(pts)
        ys = [p[1] for p in pts]
        y0 = max(0, int(math.floor(min(ys))))
        y1 = min(self.h - 1, int(math.ceil(max(ys))))
        for y in range(y0, y1 + 1):
            yc = y + 0.5
            xs = []
            for i in range(n):
                x1, y1p = pts[i]
                x2, y2p = pts[(i + 1) % n]
                if y1p <= yc < y2p:
                    xs.append(x1 + (x2 - x1) * (yc - y1p) / (y2p - y1p))
                elif y2p <= yc < y1p:
                    xs.append(x2 + (x1 - x2) * (yc - y2p) / (y1p - y2p))
            if len(xs) < 2:
                continue
            xs.sort()
            for i in range(0, len(xs) - 1, 2):
                self.clear_rect(xs[i], y, xs[i + 1], y + 1)

    def blend(self, x, y, color, a):
        """Source-over blend of a flat colour, used only for atmosphere layers."""
        if x < 0 or y < 0 or x >= self.w or y >= self.h:
            return
        i = (y * self.w + x) * 4
        ba = self.buf[i + 3]
        if ba == 0:
            self.px(x, y, alpha(color, a))
            return
        k = a / 255.0
        self.buf[i] = int(self.buf[i] * (1 - k) + color[0] * k)
        self.buf[i + 1] = int(self.buf[i + 1] * (1 - k) + color[1] * k)
        self.buf[i + 2] = int(self.buf[i + 2] * (1 - k) + color[2] * k)
        self.buf[i + 3] = max(ba, a)

    # -- primitives ----------------------------------------------------
    def rect(self, x0, y0, x1, y1, color):
        x0 = max(0, int(math.floor(x0)))
        y0 = max(0, int(math.floor(y0)))
        x1 = min(self.w, int(math.ceil(x1)))
        y1 = min(self.h, int(math.ceil(y1)))
        if x1 <= x0 or y1 <= y0:
            return
        a = color[3] if len(color) > 3 else 255
        if a == 0:
            return
        row = bytes((color[0], color[1], color[2], a)) * (x1 - x0)
        for y in range(y0, y1):
            i = (y * self.w + x0) * 4
            self.buf[i:i + len(row)] = row

    def disc(self, cx, cy, r, color):
        if r <= 0:
            return
        y0 = max(0, int(math.floor(cy - r)))
        y1 = min(self.h - 1, int(math.ceil(cy + r)))
        for y in range(y0, y1 + 1):
            dy = (y + 0.5 - cy) / r
            if abs(dy) > 1.0:
                continue
            hw = r * math.sqrt(max(0.0, 1.0 - dy * dy))
            self.rect(cx - hw, y, cx + hw, y + 1, color)

    def ellipse(self, cx, cy, rx, ry, color):
        y0 = max(0, int(math.floor(cy - ry)))
        y1 = min(self.h - 1, int(math.ceil(cy + ry)))
        for y in range(y0, y1 + 1):
            dy = (y + 0.5 - cy) / ry
            if abs(dy) > 1.0:
                continue
            hw = rx * math.sqrt(max(0.0, 1.0 - dy * dy))
            self.rect(cx - hw, y, cx + hw, y + 1, color)

    def line(self, ax, ay, bx, by, thick, color):
        dx = bx - ax
        dy = by - ay
        length = math.hypot(dx, dy)
        if length < 1e-6:
            self.disc(ax, ay, thick * 0.5, color)
            return
        nx = -dy / length * thick * 0.5
        ny = dx / length * thick * 0.5
        self.poly(((ax + nx, ay + ny), (bx + nx, by + ny),
                   (bx - nx, by - ny), (ax - nx, ay - ny)), color)
        self.disc(ax, ay, thick * 0.5, color)
        self.disc(bx, by, thick * 0.5, color)

    def poly(self, pts, color):
        n = len(pts)
        if n < 3:
            return
        ys = [p[1] for p in pts]
        y0 = max(0, int(math.floor(min(ys))))
        y1 = min(self.h - 1, int(math.ceil(max(ys))))
        for y in range(y0, y1 + 1):
            yc = y + 0.5
            xs = []
            for i in range(n):
                x1, y1p = pts[i]
                x2, y2p = pts[(i + 1) % n]
                if y1p <= yc < y2p:
                    xs.append(x1 + (x2 - x1) * (yc - y1p) / (y2p - y1p))
                elif y2p <= yc < y1p:
                    xs.append(x2 + (x1 - x2) * (yc - y2p) / (y1p - y2p))
            if len(xs) < 2:
                continue
            xs.sort()
            for i in range(0, len(xs) - 1, 2):
                self.rect(xs[i], y, xs[i + 1], y + 1, color)

    # -- building blocks ----------------------------------------------
    def frame(self, x0, y0, x1, y1, t, color):
        self.rect(x0, y0, x1, y0 + t, color)
        self.rect(x0, y1 - t, x1, y1, color)
        self.rect(x0, y0, x0 + t, y1, color)
        self.rect(x1 - t, y0, x1, y1, color)

    def arch(self, x0, y0, x1, y1, color):
        """Rect with a semicircular cap at the top, used for arches / window heads."""
        w = x1 - x0
        r = w * 0.5
        self.rect(x0, y0, x1, y1, color)
        self.ellipse(x0 + r, y0, r, r, color)

    def ink_rect(self, x0, y0, x1, y1, fill, t=2):
        self.rect(x0 - t, y0 - t, x1 + t, y1 + t, INK)
        self.rect(x0, y0, x1, y1, fill)

    def bricks(self, x0, y0, x1, y1, tone, course=9, bw=26):
        light, base, dark = tone
        self.rect(x0, y0, x1, y1, base)
        for y in range(int(y0), int(y1), course):
            self.rect(x0, y, x1, y + 1, dark)
            off = 0 if ((y - int(y0)) // course) % 2 == 0 else bw * 0.5
            for x in range(int(x0) - int(off), int(x1), bw):
                self.rect(x, y, x + 1, min(y + course, y1), dark)
        # a few lit bricks keep the flat wall from reading as a solid slab
        for i, x in enumerate(range(int(x0) + 6, int(x1) - 10, 58)):
            if i % 3 == 0:
                self.rect(x, int(y1) - course * 2, x + 18, int(y1) - course * 2 + 4, light)

    def planks(self, x0, y0, x1, y1, tone, step=16):
        light, base, dark = tone
        self.rect(x0, y0, x1, y1, base)
        for y in range(int(y0), int(y1), step):
            self.rect(x0, y, x1, y + 1, dark)
            self.rect(x0, y + 1, x1, y + 2, light)
        for x in range(int(x0), int(x1), 74):
            self.rect(x, y0, x + 1, y1, dark)

    def corrugated(self, x0, y0, x1, y1, tone, step=12):
        light, base, dark = tone
        self.rect(x0, y0, x1, y1, base)
        for x in range(int(x0), int(x1), step):
            self.rect(x, y0, x + 1, y1, dark)
            self.rect(x + 2, y0, x + 3, y1, light)

    def window(self, x0, y0, x1, y1, lit, frame_t=2):
        self.rect(x0, y0, x1, y1, INK)
        inner = C["window"] if lit else C["sky0"]
        self.rect(x0 + frame_t, y0 + frame_t, x1 - frame_t, y1 - frame_t, inner)
        self.rect(x0 + (x1 - x0) * 0.5 - 1, y0, x0 + (x1 - x0) * 0.5 + 1, y1, INK)
        self.rect(x0, y0 + (y1 - y0) * 0.58 - 1, x1, y0 + (y1 - y0) * 0.58 + 1, INK)
        if lit:
            self.rect(x0 + frame_t, y0 - 3, x1 - frame_t, y0 - 1, C["lamp"])

    def paste(self, other, dx, dy):
        for y in range(other.h):
            for x in range(other.w):
                c = other.get(x, y)
                if c[3] == 0:
                    continue
                if c[3] == 255:
                    self.px(dx + x, dy + y, c)
                else:
                    self.blend(dx + x, dy + y, (c[0], c[1], c[2]), c[3])

    def flip_v(self):
        out = Pic(self.w, self.h)
        stride = self.w * 4
        for y in range(self.h):
            src = (self.h - 1 - y) * stride
            out.buf[y * stride:(y + 1) * stride] = self.buf[src:src + stride]
        return out

    def save(self, path):
        write_png(path, self.w, self.h, self.buf)


def write_png(path, w, h, rgba):
    raw = bytearray()
    stride = w * 4
    for y in range(h):
        raw.append(0)
        raw += rgba[y * stride:(y + 1) * stride]
    data = zlib.compress(bytes(raw), 6)

    def chunk(tag, payload):
        return (struct.pack(">I", len(payload)) + tag + payload
                + struct.pack(">I", zlib.crc32(tag + payload) & 0xFFFFFFFF))

    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    folder = os.path.dirname(path)
    if folder and not os.path.isdir(folder):
        os.makedirs(folder)
    with open(path, "wb") as handle:
        handle.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr)
                     + chunk(b"IDAT", data) + chunk(b"IEND", b""))


# ---------------------------------------------------------------- L0 sky
SKY_MOON = {
    "alley": (512, 54), "street": (430, 46), "bar": (92, 60), "plaza": (330, 42),
    "docks": (150, 58), "warehouse": (520, 48), "loading": (96, 50),
    "paramount": (338, 44), "backstage": (70, 66), "hqtop": (500, 40),
}


def paint_sky(p, zone):
    p.rect(0, 0, W, H, C["sky0"])
    # three flat bands with a short dither seam so the gradient stays "no gradient"
    p.rect(0, 78, W, 208, C["sky1"])
    p.rect(0, 208, W, GROUND, C["sky2"])
    for i in range(0, W, 4):
        p.rect(i, 72, i + 3, 84, C["sky1"])
        p.rect(i + 2, 202, i + 5, 214, C["sky2"])
    # horizon glow: warm strip under the far skyline
    p.rect(0, 292, W, GROUND, C["sky2"])

    mx, my = SKY_MOON[zone]
    p.disc(mx + 1.5, my + 1.5, 23.4, C["ink2"])
    p.disc(mx, my, 23.4, C["ink"])
    p.disc(mx, my, 21.4, C["moon"])
    p.disc(mx - 7, my + 4, 11, C["moon"])

    # flat cloud strips (two tones, no gradients)
    cloud = C["sky2"]
    mid = C["sky1"]
    p.line(40, 62, 250, 62, 8, cloud)
    p.line(70, 56, 190, 56, 5, mid)
    p.line(320, 30, 520, 30, 7, cloud)
    p.line(360, 26, 470, 26, 4, mid)
    p.line(430, 118, 620, 118, 6, cloud)
    p.line(470, 112, 580, 112, 4, mid)

    if zone == "docks":
        # low sea fog band: paler than the sky, still a flat strip
        for i in range(0, 3):
            p.line(0, 250 + i * 12, W, 250 + i * 12, 2, alpha(C["far"], 120))
    if zone in ("bar", "warehouse", "loading", "backstage"):
        p.rect(0, 0, W, 42, C["ink2"])


# ---------------------------------------------------------------- L1 far
def far_city(p, seed, base=318, min_h=110, max_h=240, lit=0.30):
    rng = Random(seed)
    x = -20
    while x < W + 20:
        bw = 34 + rng.next() * 78
        bh = min_h + rng.next() * (max_h - min_h)
        body = C["far"]
        p.rect(x, base - bh, x + bw, base, body)
        p.rect(x, base - bh, x + bw, base - bh + 1.5, C["ink"])
        kind = int(rng.next() * 3)
        if kind == 0:
            p.rect(x + bw * 0.25, base - bh - 12, x + bw * 0.25 + 11, base - bh, body)
            p.rect(x + bw * 0.25, base - bh - 12, x + bw * 0.25 + 11, base - bh - 10.5, C["ink"])
        elif kind == 1:
            p.rect(x + bw * 0.62, base - bh - 22, x + bw * 0.62 + 6, base - bh, body)
            p.rect(x + bw * 0.62, base - bh - 22, x + bw * 0.62 + 6, base - bh - 20.5, C["ink"])
        else:
            p.line(x + bw * 0.5, base - bh, x + bw * 0.5, base - bh - 28, 1.2, C["ink"])
        for wy in range(int(base - bh) + 14, int(base) - 12, 18):
            for wx in range(int(x) + 7, int(x + bw) - 8, 14):
                if rng.next() < lit:
                    p.rect(wx, wy, wx + 5, wy + 6, C["lamp"])
        x += bw + 2 + rng.next() * 6


def paint_far(p, zone):
    if zone in ("warehouse", "loading"):
        return
    if zone == "docks":
        # water, hulls, cranes and warehouse roofs
        p.rect(0, 250, W, GROUND, C["sky1"])
        for y in range(254, GROUND, 8):
            for x in range(0, W, 52):
                p.rect(x + (y % 16), y, min(W, x + (y % 16) + 30), y + 1.2, C["sky2"])
        rng = Random(4242)
        x = 0
        while x < W:
            bw = 96 + rng.next() * 80
            bh = 90 + rng.next() * 90
            p.rect(x, GROUND - bh, x + bw, GROUND, C["far"])
            p.rect(x, GROUND - bh, x + bw, GROUND - bh + 1.5, C["ink"])
            for wx in range(int(x) + 8, int(x + bw) - 10, 16):
                if rng.next() < 0.35:
                    p.rect(wx, GROUND - bh + 16, wx + 6, GROUND - bh + 22, C["lamp"])
            x += bw + 10
        # gantry cranes
        for cx in (120, 470):
            p.rect(cx, 176, cx + 9, GROUND, C["ink2"])
            p.rect(cx + 3, 176, cx + 6, GROUND, C["far"])
            p.rect(cx - 70, 170, cx + 150, 176, C["ink"])
            p.rect(cx - 70, 166, cx + 150, 170, C["far"])
            p.line(cx + 90, 176, cx + 90, 240, 1.4, C["ink"])
            p.rect(cx + 70, 240, cx + 110, 248, C["brass"])
        return

    far_city(p, 90210 + len(zone), base=GROUND, min_h=120, max_h=250)

    if zone in ("alley", "street", "plaza", "bar", "paramount", "hqtop"):
        # clock tower landmark, one per zone at a different x
        cx = {"alley": 560, "street": 340, "bar": 120, "plaza": 250,
              "paramount": 470, "hqtop": 560}[zone]
        p.rect(cx, 0, cx + 46, 210, C["far"])
        p.rect(cx, 0, cx + 46, 2, C["ink"])
        p.rect(cx + 8, 210, cx + 38, 226, C["far"])
        p.rect(cx + 8, 210, cx + 38, 212, C["ink"])
        p.disc(cx + 23, 178, 11, C["ink"])
        p.disc(cx + 23, 178, 9, C["lamp"])
        p.line(cx + 23, 178, cx + 23, 171, 1.2, C["ink"])
        p.line(cx + 23, 178, cx + 28, 178, 1.2, C["ink"])


class Random(object):
    """Deterministic LCG so the output is byte identical across machines."""

    def __init__(self, seed):
        self.s = seed & 0x7FFFFFFF or 1

    def next(self):
        self.s = (self.s * 1103515245 + 12345) & 0x7FFFFFFF
        return self.s / float(0x7FFFFFFF)


# ---------------------------------------------------------------- L2 mid
def paint_mid(p, zone):
    if zone == "alley":
        mid_alley(p)
    elif zone == "street":
        mid_street(p)
    elif zone == "bar":
        mid_street(p, seed=77, narrow=True)
    elif zone == "plaza":
        mid_plaza(p)
    elif zone == "docks":
        mid_docks(p)
    elif zone == "warehouse":
        mid_warehouse(p)
    elif zone == "loading":
        mid_loading(p)
    elif zone == "paramount":
        mid_paramount(p)
    elif zone == "backstage":
        mid_backstage(p)
    else:
        mid_hqtop(p)


def mid_alley(p):
    rng = Random(5150)
    x = -10
    while x < W:
        bw = 128 + rng.next() * 62
        bh = 232 + rng.next() * 62
        tone = TONE["brick"] if rng.next() > 0.18 else TONE["plaster"]
        p.bricks(x, GROUND - bh, x + bw, GROUND, tone, 8, 24)
        p.rect(x, GROUND - bh - 6, x + bw, GROUND - bh, tone[1])
        p.rect(x, GROUND - bh - 6, x + bw, GROUND - bh - 4, INK)
        for wy in range(int(GROUND - bh) + 22, GROUND - 76, 38):
            for wx in range(int(x) + 14, int(x + bw) - 22, 28):
                p.window(wx, wy, wx + 14, wy + 20, rng.next() < 0.32)
        # drainpipe and a laundry line
        p.rect(x + bw - 12, GROUND - bh, x + bw - 8, GROUND, C["ink2"])
        if rng.next() < 0.5:
            p.line(x + 8, GROUND - bh + 46, x + bw - 14, GROUND - bh + 52, 1.2, INK)
            for i in range(4):
                lx = x + 18 + i * 26
                p.rect(lx, GROUND - bh + 48, lx + 13, GROUND - bh + 66,
                       C["paper"] if i % 2 == 0 else C["jade"])
        p.rect(x, GROUND - bh, x + 2, GROUND, INK)
        p.rect(x + bw - 2, GROUND - bh, x + bw, GROUND, INK)
        x += bw


def mid_street(p, seed=20260517, narrow=False):
    rng = Random(seed)
    x = -10
    while x < W:
        bw = 176 + rng.next() * 80
        bh = 138 + rng.next() * 54
        plaster = rng.next() < 0.35
        tone = TONE["plaster"] if plaster else TONE["brick"]
        p.bricks(x, GROUND - bh, x + bw, GROUND, tone, 9, 30)
        p.rect(x, GROUND - bh - 10, x + bw, GROUND - bh - 3, tone[0])
        p.rect(x, GROUND - bh - 3, x + bw, GROUND - bh, INK)
        p.rect(x, GROUND - bh - 11, x + bw, GROUND - bh - 10, C["ink2"])
        for wy in range(int(GROUND - bh) + 20, GROUND - 96, 34):
            for wx in range(int(x) + 18, int(x + bw) - 32, 38):
                p.window(wx, wy, wx + 20, wy + 22, rng.next() < 0.42)
        # shopfront + awning
        p.rect(x + 5, GROUND - 46, x + bw - 5, GROUND, C["brick_dk"])
        p.rect(x + 5, GROUND - 49, x + bw - 5, GROUND - 46, INK)
        p.rect(x + 12, GROUND - 40, x + bw * 0.52, GROUND - 6, C["window"])
        p.rect(x + bw * 0.58, GROUND - 42, x + bw - 12, GROUND - 4, C["wood"])
        color = C["jade"] if rng.next() < 0.5 else C["lantern"]
        p.rect(x + 3, GROUND - 66, x + bw - 3, GROUND - 50, color)
        for sx in range(int(x + 3), int(x + bw - 3), 16):
            p.rect(sx, GROUND - 66, sx + 8, GROUND - 50, C["ink2"])
        p.rect(x + 3, GROUND - 66, x + bw - 3, GROUND - 64, INK)
        p.rect(x + 3, GROUND - 52, x + bw - 3, GROUND - 50, INK)
        # hanging sign
        if rng.next() < 0.65:
            sx = x + bw * 0.45
            p.line(sx, GROUND - 66, sx, GROUND - 84, 1.4, INK)
            p.rect(sx - 22, GROUND - 98, sx + 22, GROUND - 76, INK)
            p.rect(sx - 19, GROUND - 95, sx + 19, GROUND - 79, C["brass"])
            p.rect(sx - 15, GROUND - 91, sx + 15, GROUND - 83, C["jade"])
        p.rect(x, GROUND - bh, x + 2, GROUND, INK)
        p.rect(x + bw - 2, GROUND - bh, x + bw, GROUND, INK)
        x += bw


def mid_plaza(p):
    # stone arcade: repeated arches on a plaster wall
    p.bricks(0, GROUND - 230, W, GROUND, TONE["plaster"], 26, 64)
    for i, x in enumerate(range(-20, W, 128)):
        p.rect(x, GROUND - 220, x + 16, GROUND, C["brick_dk"])
        p.rect(x + 2, GROUND - 216, x + 4, GROUND, INK)
        p.rect(x + 12, GROUND - 216, x + 14, GROUND, INK)
        ax = x + 22
        p.arch(ax - 2, GROUND - 196, ax + 78, GROUND - 30, INK)
        p.arch(ax, GROUND - 192, ax + 76, GROUND - 34, C["sky0"])
        p.rect(ax + 36, GROUND - 196, ax + 40, GROUND - 34, C["ink2"])
        p.rect(ax, GROUND - 120, ax + 76, GROUND - 116, C["ink2"])
        # banner in every other arch
        if i % 2 == 0:
            p.rect(ax + 16, GROUND - 180, ax + 60, GROUND - 70, C["crimson"])
            p.rect(ax + 20, GROUND - 176, ax + 56, GROUND - 172, C["gold"])
            p.rect(ax + 20, GROUND - 78, ax + 56, GROUND - 74, C["gold"])
            p.rect(ax + 34, GROUND - 160, ax + 42, GROUND - 100, C["gold"])
            p.frame(ax + 16, GROUND - 180, ax + 60, GROUND - 70, 2, INK)
    p.rect(0, GROUND - 234, W, GROUND - 228, C["paper2"])
    p.rect(0, GROUND - 228, W, GROUND - 226, INK)


def mid_docks(p):
    rng = Random(8811)
    x = 0
    while x < W:
        bw = 104 + rng.next() * 70
        bh = 92 + rng.next() * 90
        pick = int(rng.next() * 3)
        tone = TONE["jade"] if pick == 0 else (TONE["brick"] if pick == 1 else TONE["iron"])
        base = GROUND - 6
        p.corrugated(x, base - bh, x + bw, base, tone, 10)
        p.rect(x, base - bh - 5, x + bw, base - bh, tone[0])
        p.rect(x, base - bh - 5, x + bw, base - bh - 3, INK)
        p.rect(x + 3, base - bh + 12, x + bw - 3, base - bh + 18, C["brass"])
        p.rect(x, base - 3, x + bw, base, INK)
        p.rect(x, base - bh, x + 2, base, INK)
        p.rect(x + bw - 2, base - bh, x + bw, base, INK)
        # stacked second layer
        if rng.next() < 0.45:
            p.corrugated(x + 16, base - bh - 44, x + bw - 10, base - bh - 4, TONE["iron"], 9)
            p.frame(x + 16, base - bh - 44, x + bw - 10, base - bh - 4, 2, INK)
        x += bw + 14
    # overhead gantry beam
    p.rect(0, 64, W, 72, C["ink2"])
    p.rect(0, 72, W, 75, INK)
    for gx in range(40, W, 210):
        p.line(gx, 75, gx + 60, 150, 3, C["ink2"])
        p.line(gx + 60, 150, gx + 120, 75, 3, C["ink2"])
        p.rect(gx + 40, 120, gx + 82, 128, C["brass"])


def mid_warehouse(p):
    # roof deck: interiors must not show the moon through the ceiling
    p.rect(0, 0, W, 60, C["ink2"])
    p.rect(0, 0, W, 6, C["ink"])
    for wx in range(40, W - 40, 150):
        p.rect(wx, 14, wx + 84, 34, C["iron"])
        p.rect(wx + 4, 18, wx + 80, 30, C["window"])
        p.rect(wx + 40, 18, wx + 43, 30, C["ink2"])
    p.corrugated(0, 60, W, GROUND, TONE["iron"], 13)
    p.rect(0, 60, W, 64, INK)
    p.rect(0, 54, W, 60, C["ink2"])
    # roof trusses
    for tx in range(0, W, 96):
        p.line(tx, 60, tx + 48, 92, 3, C["ink2"])
        p.line(tx + 48, 92, tx + 96, 60, 3, C["ink2"])
    p.rect(0, 88, W, 92, INK)
    # high windows, 40 % lit
    for i, wx in enumerate(range(24, W - 60, 108)):
        p.window(wx, 104, wx + 62, 146, i % 3 != 2)
    # racks and doors at floor level
    for bx in range(-20, W, 160):
        p.rect(bx, 190, bx + 122, GROUND, C["ink2"])
        p.rect(bx + 4, 194, bx + 118, GROUND - 2, C["iron"])
        for level in range(3):
            sy = 232 + level * 30
            p.rect(bx + 4, sy, bx + 118, sy + 3, INK)
            for b in range(3):
                p.rect(bx + 12 + b * 36, sy - 22, bx + 42 + b * 36, sy, TONE["wood"][1])
        p.rect(bx, 190, bx + 4, GROUND, INK)
        p.rect(bx + 118, 190, bx + 122, GROUND, INK)
    p.rect(0, GROUND - 3, W, GROUND, INK)


def mid_loading(p):
    p.rect(0, 0, W, 90, C["ink2"])
    p.rect(0, 0, W, 6, C["ink"])
    for wx in range(60, W - 60, 190):
        p.rect(wx, 18, wx + 96, 44, C["iron"])
        p.rect(wx + 4, 22, wx + 92, 40, C["sky1"])
    p.bricks(0, 90, W, GROUND, TONE["plaster"], 24, 80)
    p.rect(0, 84, W, 90, C["ink2"])
    p.rect(0, 84, W, 86, INK)
    # roller shutters and a lit office bay
    for i, bx in enumerate(range(-20, W, 214)):
        if i % 3 == 2:
            p.rect(bx + 14, 120, bx + 170, 250, INK)
            p.rect(bx + 20, 126, bx + 164, 244, C["jade"])
            p.rect(bx + 32, 150, bx + 152, 158, C["paper"])
            p.rect(bx + 32, 172, bx + 152, 178, C["paper"])
            continue
        p.rect(bx, 112, bx + 176, 268, INK)
        p.rect(bx + 5, 117, bx + 171, 263, C["iron"])
        for y in range(120, 262, 7):
            p.rect(bx + 5, y, bx + 171, y + 1.4, C["ink2"])
        p.rect(bx + 5, 250, bx + 171, 258, C["brass"])
        for hx in range(int(bx), int(bx + 176), 20):
            p.rect(hx, 104, hx + 10, 114, C["lantern"])
        p.rect(bx, 100, bx + 176, 104, INK)
    p.rect(0, 282, W, 292, C["gold"])
    for sx in range(0, W, 32):
        p.rect(sx, 282, sx + 16, 292, C["ink2"])


def mid_paramount(p):
    """Night view behind the ballroom arches: sky, distant skyline, moon, warm haze."""
    p.rect(0, 0, W, GROUND, C["sky0"])
    p.rect(0, 120, W, 260, C["sky1"])
    p.rect(0, 244, W, GROUND, C["sky2"])
    far_city(p, 5511, base=314, min_h=70, max_h=150, lit=0.28)
    p.disc(418, 166, 20, C["ink"])
    p.disc(418, 166, 18, C["moon"])
    p.disc(410, 160, 7, C["moon"])
    for x in range(0, W, 96):
        p.rect(x + 30, 250, x + 34, 314, C["ink2"])
    # faint gold haze under the skyline
    for i in range(3):
        p.line(0, 292 + i * 7, W, 292 + i * 7, 2, alpha(C["lamp"], 26))


def mid_backstage(p):
    p.bricks(0, 20, W, GROUND, TONE["brick"], 14, 34)
    p.rect(0, 20, W, 26, C["ink2"])
    p.rect(0, 20, W, 22, INK)
    for i, x in enumerate(range(-30, W, 250)):
        p.rect(x, 70, x + 96, 250, INK)
        p.rect(x + 5, 75, x + 91, 245, C["wood"])
        p.rect(x + 12, 150, x + 84, 240, C["ink2"])
        p.disc(x + 48, 122, 12, C["gold"])
        p.rect(x + 42, 104, x + 54, 140, C["gold"])
        p.rect(x + 26, 116, x + 70, 128, C["gold"])
        p.disc(x + 48, 122, 6, C["wood"])
        p.rect(x + 78, 160, x + 86, 176, C["brass"])
        if i % 2 == 0:
            p.line(x + 140, 20, x + 140, 320, 5, C["ink2"])
            p.line(x + 142, 20, x + 142, 320, 1.5, C["iron"])
    p.rect(0, 296, W, 302, C["ink2"])
    p.rect(0, 300, W, 304, C["iron"])
    p.rect(0, GROUND - 3, W, GROUND, INK)


def mid_hqtop(p):
    far_city(p, 66123, base=GROUND, min_h=90, max_h=190, lit=0.22)
    # rooftop blocks in front of the skyline
    for x in range(-20, W, 190):
        p.rect(x, 210, x + 150, GROUND, C["ink2"])
        p.rect(x, 210, x + 150, 214, INK)
        p.rect(x + 18, 236, x + 60, 260, C["iron"])
        p.rect(x + 90, 226, x + 128, 254, C["iron"])
        p.rect(x + 20, 240, x + 56, 244, C["ink2"])
        p.line(x + 124, 210, x + 124, 176, 2, C["ink2"])
        p.disc(x + 124, 174, 3, C["lantern"])
    p.rect(0, 300, W, GROUND, C["ink2"])


# ---------------------------------------------------------------- L3 play
def paint_play(p, zone):
    if zone == "alley":
        play_alley(p)
    elif zone == "street":
        play_street(p)
    elif zone == "bar":
        play_bar(p)
    elif zone == "plaza":
        play_plaza(p)
    elif zone == "docks":
        play_docks(p)
    elif zone == "warehouse":
        play_warehouse(p)
    elif zone == "loading":
        play_loading(p)
    elif zone == "paramount":
        play_paramount(p)
    elif zone == "backstage":
        play_backstage(p)
    else:
        play_hqtop(p)


def play_alley(p):
    # low alley walls at the tile edges, open middle so L1/L2 parallax reads
    for x0, x1 in ((0, 96), (544, 640)):
        p.bricks(x0, 168, x1, GROUND, TONE["brick"], 9, 24)
        p.rect(x0, 162, x1, 170, C["brush"] if False else C["brick_lt"])
        p.rect(x0, 162, x1, 166, INK)
        p.rect(x0, 168, x0 + 2, GROUND, INK)
        p.rect(x1 - 2, 168, x1, GROUND, INK)
        p.rect(x0, GROUND - 3, x1, GROUND, INK)
        # drainpipe
        p.rect(x0 + 18 if x0 == 0 else x1 - 24, 168, (x0 + 22) if x0 == 0 else (x1 - 20), GROUND, C["ink2"])
    # brick gate pier in the middle
    p.bricks(272, 196, 368, GROUND, TONE["brick"], 9, 24)
    p.arch(272, 196, 368, GROUND, TONE["brick"][1])
    p.arch(282, 214, 358, GROUND, C["sky0"])
    p.rect(282, 300, 358, GROUND, C["sky1"])
    p.rect(272, 190, 368, 198, C["brick_lt"])
    p.rect(272, 188, 368, 192, INK)
    p.rect(272, 196, 276, GROUND, INK)
    p.rect(364, 196, 368, GROUND, INK)
    p.line(284, 300, 356, 300, 2, INK)
    # bins and litter
    p.rect(150, 286, 182, GROUND, C["iron"])
    p.rect(150, 282, 182, 288, C["u_lt"])
    p.rect(150, 282, 182, 284, INK)
    p.rect(210, 296, 240, GROUND, C["ink2"])
    p.rect(440, 288, 470, GROUND, C["iron"])
    p.rect(440, 284, 470, 290, C["u_lt"])
    p.rect(440, 284, 470, 286, INK)


def play_street(p):
    # continuous kerb + shop bases; upper half stays open for L2
    p.rect(0, 306, W, GROUND, C["wood"])
    p.rect(0, 300, W, 308, C["wood_lt"])
    p.rect(0, 298, W, 302, INK)
    p.rect(0, GROUND - 2, W, GROUND, INK)
    # bus stop shelter at x 400..520
    p.rect(400, 226, 520, 232, INK)
    p.rect(404, 230, 516, 234, C["iron"])
    p.rect(406, 232, 412, GROUND, C["iron"])
    p.rect(508, 232, 514, GROUND, C["iron"])
    p.rect(414, 240, 506, 292, C["jade"])
    p.rect(414, 240, 506, 244, INK)
    p.rect(414, 288, 506, 292, INK)
    p.rect(436, 220, 484, 228, C["brass"])
    # stone bollards
    for bx in (90, 190, 300, 560):
        p.rect(bx, 288, bx + 18, GROUND, C["u_base"])
        p.rect(bx, 284, bx + 18, 292, C["paper2"])
        p.rect(bx, 284, bx + 18, 286, INK)
        p.rect(bx, 288, bx + 2, GROUND, INK)
        p.rect(bx + 16, 288, bx + 18, GROUND, INK)


def play_bar(p):
    # full interior wall; three punched windows show the mid street layer
    p.planks(0, 250, W, GROUND, TONE["wood"], 14)
    p.bricks(0, 0, W, 250, TONE["brick"], 10, 34)
    p.rect(0, 246, W, 252, C["wood_lt"])
    p.rect(0, 244, W, 248, INK)
    # mirror / shelf bays
    for bx in (36, 236, 436):
        p.rect(bx, 120, bx + 168, 238, INK)
        p.rect(bx + 4, 124, bx + 164, 234, C["ink2"])
        for sy in (150, 186, 222):
            p.rect(bx + 8, sy, bx + 160, sy + 3, C["wood_lt"])
            for i in range(6):
                bxx = bx + 18 + i * 24
                p.rect(bxx, sy - 16, bxx + 7, sy, C["jade"] if i % 3 == 0 else (C["brass"] if i % 3 == 1 else C["lantern"]))
                p.rect(bxx + 2, sy - 20, bxx + 5, sy - 16, C["paper2"])
        p.rect(bx + 70, 96, bx + 98, 120, C["brass"])
        p.rect(bx + 76, 100, bx + 92, 114, C["lamp"])
    # punched openings: clear alpha so L2 / sky shows through
    for wx in (104, 304, 504):
        p.clear_rect(wx, 60, wx + 96, 108)
        p.frame(wx - 6, 54, wx + 102, 114, 3, INK)
        p.rect(wx - 4, 108, wx + 100, 112, C["brass"])
        p.line(wx + 48, 60, wx + 48, 108, 2, INK)
        p.line(wx, 84, wx + 96, 84, 2, INK)
    # wainscot rails and door at the right
    p.rect(0, 262, W, 266, C["brick_dk"])
    p.rect(0, GROUND - 4, W, GROUND, INK)
    p.rect(548, 198, 620, GROUND, INK)
    p.rect(552, 202, 616, GROUND, C["wood"])
    p.rect(566, 212, 602, 236, C["window"])
    p.rect(580, 262, 590, 272, C["brass"])


def play_plaza(p):
    # balustrade + central iron gate; open above 230
    p.rect(0, 300, W, GROUND, C["u_base"])
    p.rect(0, 296, W, 302, C["paper2"])
    p.rect(0, 294, W, 298, INK)
    for bx in range(0, W, 40):
        p.rect(bx + 4, 274, bx + 20, 296, C["paper2"])
        p.rect(bx + 4, 274, bx + 6, 296, INK)
        p.rect(bx + 18, 274, bx + 20, 296, INK)
        p.rect(bx + 4, 272, bx + 20, 276, INK)
    p.rect(0, GROUND - 3, W, GROUND, INK)
    # gate arch
    p.rect(252, 210, 388, GROUND, INK)
    p.rect(258, 216, 382, GROUND, C["iron"])
    p.arch(258, 216, 382, GROUND, C["iron"])
    p.arch(276, 236, 364, GROUND, C["sky0"])
    for gx in range(280, 362, 10):
        p.rect(gx, 240, gx + 3, GROUND, C["ink2"])
    p.rect(252, 204, 388, 212, INK)
    p.rect(256, 206, 384, 210, C["brass"])
    p.disc(320, 224, 8, C["gold"])
    p.disc(320, 224, 5, C["brass"])
    # banner poles
    for bx in (52, 588):
        p.rect(bx, 150, bx + 6, GROUND, C["wood"])
        p.rect(bx, 146, bx + 6, 152, C["brass"])
        p.rect(bx + 6, 156, bx + 52, 236, C["crimson"])
        p.rect(bx + 6, 156, bx + 52, 160, C["gold"])
        p.rect(bx + 6, 156, bx + 9, 236, INK)
        p.rect(bx + 49, 156, bx + 52, 236, INK)


def play_docks(p):
    # quay wall, bollards and crate stacks
    p.rect(0, 300, W, GROUND, C["u_base"])
    p.rect(0, 296, W, 302, C["paper2"])
    p.rect(0, 294, W, 298, INK)
    p.rect(0, 308, W, 312, C["iron"])
    for bx in (60, 220, 500, 600):
        p.rect(bx - 8, 286, bx + 8, 302, C["iron"])
        p.disc(bx, 286, 9, C["iron"])
        p.rect(bx - 3, 278, bx + 3, 290, C["ink2"])
        p.disc(bx, 278, 3, C["ink2"])
    for x, h in ((110, 54), (400, 44), (430, 66)):
        p.corrugated(x, 302 - h, x + 78, 302, TONE["wood"], 9)
        p.frame(x, 302 - h, x + 78, 302, 2, INK)
        p.rect(x + 6, 302 - h + 10, x + 72, 302 - h + 16, C["brass"])
    p.rect(0, GROUND - 2, W, GROUND, INK)
    p.line(0, 312, W, 312, 2, C["ink2"])


def play_warehouse(p):
    p.corrugated(0, 170, W, GROUND, TONE["iron"], 12)
    p.rect(0, 164, W, 172, C["ink2"])
    p.rect(0, 164, W, 168, INK)
    # structural columns
    for cx in range(0, W, 128):
        p.rect(cx, 150, cx + 14, GROUND, C["ink2"])
        p.rect(cx + 2, 150, cx + 12, GROUND, C["iron"])
        p.rect(cx + 2, 150, cx + 12, 154, INK)
    # rack bays
    for bx in range(40, W, 256):
        p.rect(bx, 214, bx + 180, GROUND, C["ink"])
        p.rect(bx + 4, 218, bx + 176, GROUND, C["brick_dk"])
        for sy in (250, 282):
            p.rect(bx + 4, sy, bx + 176, sy + 4, C["iron"])
            for i in range(4):
                p.rect(bx + 12 + i * 42, sy - 20, bx + 44 + i * 42, sy, C["wood"] if i % 2 == 0 else C["plaster"])
                p.rect(bx + 12 + i * 42, sy - 20, bx + 44 + i * 42, sy - 18, INK)
        p.rect(bx, 214, bx + 4, GROUND, INK)
        p.rect(bx + 176, 214, bx + 180, GROUND, INK)
    p.rect(0, GROUND - 3, W, GROUND, INK)


def play_loading(p):
    p.bricks(0, 150, W, GROUND, TONE["plaster"], 24, 80)
    p.rect(0, 144, W, 152, C["ink2"])
    p.rect(0, 144, W, 148, INK)
    # dock opening with a dark interior
    p.rect(48, 172, 250, GROUND, INK)
    p.rect(54, 178, 244, GROUND, C["ink2"])
    for y in range(184, GROUND, 10):
        p.rect(54, y, 244, y + 1.4, C["iron"])
    p.rect(48, 166, 250, 174, C["lantern"])
    for hx in range(52, 248, 18):
        p.rect(hx, 166, hx + 9, 174, C["ink2"])
    # second bay: roller door
    p.rect(390, 160, 590, GROUND, INK)
    p.rect(396, 166, 584, GROUND, C["iron"])
    for y in range(172, GROUND, 8):
        p.rect(396, y, 584, y + 1.6, C["ink2"])
    p.rect(396, 290, 584, 300, C["brass"])
    # hazard band + bumper posts
    p.rect(0, 300, W, 310, C["gold"])
    for sx in range(0, W, 30):
        p.rect(sx, 300, sx + 15, 310, C["ink2"])
    for bx in (280, 340, 620):
        p.rect(bx, 286, bx + 14, 302, C["iron"])
        p.disc(bx + 7, 286, 8, C["iron"])
    p.rect(0, GROUND - 3, W, GROUND, INK)


def play_paramount(p):
    # marble wainscot + arches punched through to the ballroom mid layer
    p.rect(0, 236, W, GROUND, C["plaster"])
    for x in range(0, W, 80):
        p.rect(x, 244, x + 2, 306, C["brick_dk"])
        p.rect(x + 6, 248, x + 74, 302, C["paper2"])
        p.rect(x + 10, 298, x + 70, 302, C["paper"])
    p.rect(0, 232, W, 240, C["paper2"])
    p.rect(0, 230, W, 234, INK)
    p.rect(0, 300, W, 306, C["ink"])
    p.rect(0, GROUND - 3, W, GROUND, INK)
    p.bricks(0, 0, W, 232, TONE["brick"], 10, 36)
    for wx in (56, 276, 496):
        # punched arch: the ballroom mid layer shows through
        p.arch(wx - 7, 49, wx + 135, 232, INK)
        p.clear_arch(wx, 56, wx + 128, 232)
        p.rect(wx - 7, 54, wx + 135, 60, INK)
        p.rect(wx - 4, 214, wx + 132, 224, C["brass"])
        p.rect(wx - 4, 214, wx + 132, 217, INK)
        p.line(wx + 64, 60, wx + 64, 216, 3, INK)
        p.line(wx, 132, wx + 128, 132, 3, INK)
        p.rect(wx - 10, 224, wx + 138, 232, C["gold"])
    # gold pilasters between arches
    for px in (208, 428):
        p.rect(px, 60, px + 16, 232, C["ink"])
        p.rect(px + 3, 64, px + 13, 228, C["brass"])
        p.rect(px + 3, 64, px + 13, 70, C["gold"])
    p.rect(0, 0, W, 6, C["ink2"])


def play_backstage(p):
    p.rect(0, 0, W, 36, C["ink2"])
    p.rect(0, 0, W, 5, C["ink"])
    p.bricks(0, 30, W, GROUND, TONE["brick"], 13, 32)
    p.rect(0, 30, W, 36, C["ink2"])
    p.rect(0, 30, W, 33, INK)
    # dressing room doors
    for i, x in enumerate((60, 300, 520)):
        p.rect(x, 150, x + 82, GROUND, INK)
        p.rect(x + 4, 154, x + 78, GROUND, C["wood"])
        p.rect(x + 8, 160, x + 74, 232, C["wood_lt"])
        p.rect(x + 8, 160, x + 74, 164, INK)
        p.rect(x + 10, 168, x + 72, 228, C["wood"])
        p.disc(x + 41, 192, 10, C["gold"])
        p.rect(x + 36, 176, x + 46, 208, C["gold"])
        p.rect(x + 24, 186, x + 58, 198, C["gold"])
        p.disc(x + 41, 192, 5, C["wood"])
        p.rect(x + 70, 222, x + 76, 232, C["brass"])
    # pipe run and junction boxes
    p.line(0, 86, W, 86, 6, C["ink2"])
    p.line(0, 88, W, 88, 2, C["iron"])
    for px in (110, 360):
        p.rect(px, 76, px + 34, 98, C["ink"])
        p.rect(px + 3, 79, px + 31, 95, C["iron"])
        p.disc(px + 17, 87, 5, C["brass"])
    # hanging practical bulb
    for bx in (200, 460):
        p.line(bx, 36, bx, 68, 1.4, INK)
        p.disc(bx, 72, 7, C["ink"])
        p.disc(bx, 72, 5, C["lamp"])
    p.rect(0, GROUND - 16, W, GROUND, C["wood"])
    p.rect(0, GROUND - 16, W, GROUND - 13, C["wood_lt"])
    p.rect(0, GROUND - 3, W, GROUND, INK)


def play_hqtop(p):
    # rooftop parapet; open skyline above so L1/L2 read
    p.rect(0, 268, W, GROUND, C["u_base"])
    p.rect(0, 260, W, 270, C["paper2"])
    p.rect(0, 258, W, 263, INK)
    p.rect(0, 300, W, 306, C["ink2"])
    p.rect(0, GROUND - 3, W, GROUND, INK)
    # AC units and a stair hut
    for x, w, h in ((70, 84, 46), (250, 70, 38), (520, 96, 54)):
        p.rect(x, 262 - h, x + w, 262, INK)
        p.rect(x + 4, 266 - h, x + w - 4, 260, C["iron"])
        for gy in range(272 - h, 256, 10):
            p.rect(x + 8, gy, x + w - 8, gy + 2, C["ink2"])
        p.disc(x + w * 0.5, 262 - h * 0.5, 8, C["ink"])
        p.disc(x + w * 0.5, 262 - h * 0.5, 6, C["u_lt"])
    p.rect(380, 186, 470, 262, C["ink2"])
    p.rect(380, 180, 470, 190, INK)
    p.rect(386, 190, 464, 262, C["brick_dk"])
    p.rect(410, 214, 440, 262, INK)
    p.rect(414, 218, 436, 262, C["ink2"])
    # antenna mast
    p.rect(150, 120, 154, 262, C["ink2"])
    p.line(152, 120, 120, 96, 2, INK)
    p.line(152, 120, 184, 96, 2, INK)
    p.disc(152, 118, 4, C["lantern"])


# ---------------------------------------------------------------- L4 fore
def paint_fore(p, zone):
    ink = alpha(C["ink"], 210)
    soft = alpha(C["ink"], 170)
    if zone in ("alley", "street", "plaza", "hqtop"):
        for x in (58, 388):
            p.line(x, GROUND, x, 214, 4, ink)
            p.line(x, 216, x + 26, 210, 3, ink)
            p.disc(x + 28, 208, 8, ink)
            p.rect(x - 6, GROUND - 10, x + 6, GROUND, ink)
        # sagging cables, upper corners only
        for cx in (-20, 420):
            prev = (cx, 62)
            for i in range(1, 9):
                nx = cx + i * 30
                ny = 62 + math.sin(i / 8.0 * math.pi) * 22
                p.line(prev[0], prev[1], nx, ny, 1.4, soft)
                prev = (nx, ny)
        if zone == "plaza":
            p.rect(0, 344, W, GROUND, ink)
    elif zone == "docks":
        for x in (40, 610):
            p.line(x, 0, x, 150, 2, soft)
            p.rect(x - 8, 148, x + 8, 162, ink)
        p.line(0, 330, W, 330, 5, ink)
        p.line(0, 336, W, 336, 2, soft)
    elif zone in ("warehouse", "loading"):
        for x in (36, 604):
            p.line(x, 0, x, 120, 3, soft)
            p.rect(x - 10, 118, x + 10, 130, ink)
        p.rect(0, 332, W, 340, ink)
        for bx in (150, 470):
            p.line(bx, 0, bx, 60, 1.4, soft)
            p.disc(bx, 64, 6, ink)
    elif zone == "bar":
        for x in (34, 606):
            p.line(x, 0, x, 96, 1.4, soft)
            p.rect(x - 14, 94, x + 14, 110, ink)
            p.disc(x, 116, 7, ink)
            p.disc(x, 116, 4, alpha(C["lamp"], 180))
        p.rect(0, 338, W, GROUND, ink)
    elif zone == "paramount":
        # curtain edges and a chandelier silhouette, kept out of the head band
        for x in (0, 596):
            p.rect(x, 0, x + 44, GROUND, alpha(C["ink"], 190))
            for fx2 in range(x + 8, x + 40, 10):
                p.line(fx2, 0, fx2, GROUND, 1.2, alpha(C["ink2"], 200))
        p.disc(320, 26, 14, ink)
        p.line(320, 0, 320, 12, 1.4, soft)
        p.rect(0, 340, W, GROUND, ink)
    elif zone == "backstage":
        for x in (28, 612):
            p.line(x, 0, x, 130, 5, soft)
            p.line(x + 6, 0, x + 6, 130, 2, ink)
            p.rect(x - 12, 128, x + 18, 142, ink)
        p.rect(0, 336, W, GROUND, ink)
    else:
        p.rect(0, 340, W, GROUND, ink)


# ---------------------------------------------------------------- FX 0.5
def paint_fx(p, zone):
    if zone in ("alley", "street", "plaza", "docks", "hqtop"):
        rng = Random(777 + len(zone))
        for _ in range(46):
            x = rng.next() * W
            y = rng.next() * H
            ln = 24 + rng.next() * 26
            p.line(x, y, x - ln * 0.36, y + ln, 1.1, alpha(C["paper"], 46))
        for _ in range(70):
            x = rng.next() * W
            y = rng.next() * H
            p.disc(x, y, 1 + rng.next() * 1.4, alpha(C["lamp"], 30))
        if zone == "docks":
            for sx in (120, 470):
                for i in range(6):
                    p.disc(sx + i * 3, 300 - i * 18, 12 + i * 5, alpha(C["smoke"], 10))
        if zone == "hqtop":
            for i in range(3):
                p.line(0, 60 + i * 40, W, 100 + i * 40, 18, alpha(C["lamp"], 8))
    elif zone == "bar":
        for x in (120, 320, 520):
            p.poly(((x - 40, 0), (x + 40, 0), (x + 110, GROUND), (x - 110, GROUND)), alpha(C["lamp"], 9))
        for _ in range(40):
            x = Random(33 + len(zone)).next() * W
            p.blend(int(x), int((x * 7) % 280 + 20), C["smoke"], 26)
    elif zone == "paramount":
        for x in (160, 440):
            p.poly(((x - 30, 0), (x + 30, 0), (x + 90, GROUND), (x - 90, GROUND)), alpha(C["lamp"], 10))
        for _ in range(50):
            x = Random(71 + len(zone)).next() * W
            y = Random(17 + len(zone)).next() * 300
            p.px(int(x), int(y), alpha(C["gold"], 60))
    elif zone in ("warehouse", "loading"):
        for x in (110, 330, 550):
            p.poly(((x - 26, 0), (x + 26, 0), (x + 100, GROUND), (x - 100, GROUND)), alpha(C["lamp"], 10))
        for _ in range(60):
            x = Random(91 + len(zone)).next() * W
            y = Random(43 + len(zone)).next() * 300
            p.px(int(x), int(y), alpha(C["paper"], 34))
    elif zone == "backstage":
        for x in (200, 460):
            p.poly(((x - 18, 0), (x + 18, 0), (x + 60, GROUND), (x - 60, GROUND)), alpha(C["lamp"], 8))
        for _ in range(50):
            x = Random(13 + len(zone)).next() * W
            y = Random(29 + len(zone)).next() * 300
            p.px(int(x), int(y), alpha(C["paper"], 28))


def render_env(zone, layer):
    p = Pic(W, H)
    if layer == "sky":
        paint_sky(p, zone)
    elif layer == "far":
        paint_far(p, zone)
    elif layer == "mid":
        paint_mid(p, zone)
    elif layer == "play":
        paint_play(p, zone)
    elif layer == "fore":
        paint_fore(p, zone)
    else:
        paint_fx(p, zone)
    return p


# ---------------------------------------------------------------- covers
COVER = {
    "wood": ("460", (60, 40)),
    "metal": ("461", (54, 46)),
    "masonry": ("462", (64, 56)),
    "explosive": ("463", (26, 36)),
}


def cover_pic(kind, state):
    """PPU 4 sprite: canvas = collision size x 4 px, pivot bottom-left, 9.6 px outer ink."""
    width_u, height_u = COVER[kind][1]
    w = width_u * 4
    h = height_u * 4
    p = Pic(w, h)
    t = 10  # 2.4 u outer contour at PPU 4

    if kind == "wood":
        tone = TONE["wood"]
        p.rect(0, 0, w, h, tone[1])
        p.rect(0, 0, w, h - 14, tone[1])
        # plank body
        for y in range(4, h - 4, 40):
            p.rect(4, y, w - 4, y + 3, tone[2])
            p.rect(4, y + 3, w - 4, y + 6, tone[0])
        p.rect(10, 0, 16, h, tone[2])
        p.rect(w - 16, 0, w - 10, h, tone[2])
        # brass corners
        for cx, cy in ((14, 14), (w - 34, 14), (14, h - 44), (w - 34, h - 44)):
            p.rect(cx, cy, cx + 20, cy + 20, C["brass"])
            p.rect(cx, cy, cx + 20, cy + 3, C["lamp"])
            p.frame(cx, cy, cx + 20, cy + 20, 2, INK)
        if state in ("broken", "ruined"):
            p.line(30, h - 28, w * 0.55, h * 0.5, 4, tone[2])
            p.line(w * 0.55, h * 0.5, w - 34, h - 22, 4, tone[2])
            p.line(w * 0.55, h * 0.5, w * 0.46, h - 18, 3, tone[2])
            p.rect(w * 0.42, h * 0.46, w * 0.55, h * 0.52, C["ink2"])
        if state == "broken":
            # splintered top edge and a missing corner
            p.clear_poly(((w - 40, 0), (w, 0), (w, 26), (w - 16, 14), (w - 34, 20)))
            p.rect(w - 34, 0, w - 20, 8, tone[0])
            p.rect(w - 26, 6, w - 18, 14, tone[0])
        if state == "ruined":
            p.clear_rect(0, 0, w, h)
            # collapsed plank heap occupying the bottom 45 %
            p.rect(0, 0, w, h * 0.30, tone[2])
            for i, (x, y, pw, ph) in enumerate((
                (6, h * 0.16, w * 0.44, 16), (w * 0.46, h * 0.10, w * 0.40, 14),
                (w * 0.18, h * 0.30, w * 0.34, 13), (w * 0.60, h * 0.28, w * 0.30, 12),
                (w * 0.04, h * 0.05, w * 0.22, 10))):
                p.rect(x, y, x + pw, y + ph, tone[0] if i % 2 else tone[1])
                p.rect(x, y, x + pw, y + 3, tone[2])
            p.rect(w * 0.30, h * 0.22, w * 0.34, h * 0.34, INK)
            p.rect(w * 0.66, h * 0.30, w * 0.69, h * 0.40, INK)
        if state == "debris":
            p.clear_rect(0, 0, w, h)
            for i, (x, y, pw, ph, ang) in enumerate((
                (8, 8, 64, 10, 0), (80, 20, 54, 8, 0), (30, 34, 40, 8, 0),
                (120, 44, 60, 10, 0), (150, 10, 44, 7, 0))):
                p.rect(x, y, x + pw, y + ph, tone[0] if i % 2 else tone[1])
                p.rect(x, y, x + pw, y + 3, tone[2])
            p.rect(70, 52, 78, 58, C["brass"])
            p.rect(140, 30, 146, 36, C["brass"])
    elif kind == "metal":
        tone = TONE["iron"]
        p.rect(0, 0, w, h, tone[1])
        p.rect(0, h - 12, w, h, tone[0])
        p.rect(w * 0.5 - 3, 0, w * 0.5 + 3, h - 12, tone[2])
        for rx, ry in ((16, 16), (w - 24, 16), (16, h - 30), (w - 24, h - 30), (w * 0.5, h * 0.5)):
            p.disc(rx, ry, 8, INK)
            p.disc(rx, ry, 6, C["brass"])
        p.rect(w - 46, h * 0.42, w - 32, h * 0.58, C["brass"])
        p.rect(10, 10, w - 10, 30, C["lantern"])
        p.rect(10, 10, w - 10, 14, C["ink"])
        if state in ("broken", "ruined"):
            p.line(24, h - 30, w * 0.44, h * 0.55, 4, tone[2])
            p.line(w * 0.44, h * 0.55, w - 50, h - 24, 4, tone[2])
            p.disc(w * 0.62, h * 0.66, 12, INK)
            p.disc(w * 0.62, h * 0.66, 9, C["ink2"])
            p.line(w * 0.28, h * 0.72, w * 0.36, h * 0.44, 3, C["ink2"])
        if state == "broken":
            p.rect(w * 0.36, h * 0.30, w * 0.52, h * 0.40, C["ink2"])
            p.rect(w * 0.38, h * 0.32, w * 0.50, h * 0.38, tone[1])
            p.clear_poly(((w - 34, 0), (w, 0), (w, 30), (w - 22, 40)))
        if state == "ruined":
            p.clear_rect(0, 0, w, h)
            p.rect(0, 0, w, h * 0.30, tone[2])
            p.rect(4, h * 0.14, w * 0.52, h * 0.30, tone[1])
            p.rect(w * 0.30, h * 0.06, w * 0.66, h * 0.20, tone[0])
            p.rect(w * 0.10, h * 0.30, w * 0.22, h * 0.36, C["brass"])
            p.rect(w * 0.70, h * 0.24, w * 0.80, h * 0.29, C["brass"])
        if state == "debris":
            p.clear_rect(0, 0, w, h)
            p.rect(10, 12, 70, 52, tone[1])
            p.rect(12, 16, 68, 22, tone[0])
            p.rect(80, 24, 128, 44, tone[0])
            p.rect(96, 50, 116, 58, C["brass"])
            p.poly(((58, 8), (76, 4), (92, 22), (74, 30)), tone[2])
    elif kind == "masonry":
        tone = TONE["brick"]
        p.bricks(0, 0, w, h, tone, 36, 104)
        p.rect(0, h - 16, w, h, C["paper2"])
        p.rect(0, h - 16, w, h - 12, INK)
        if state in ("broken", "ruined"):
            p.line(w * 0.30, h - 14, w * 0.42, h * 0.52, 4, tone[2])
            p.line(w * 0.42, h * 0.52, w * 0.66, h * 0.30, 4, tone[2])
            p.line(w * 0.66, h * 0.30, w * 0.72, h * 0.10, 3, tone[2])
            p.line(w * 0.42, h * 0.52, w * 0.56, h - 6, 3, tone[2])
            p.rect(w * 0.62, h * 0.44, w * 0.72, h * 0.52, C["brick_dk"])
        if state == "broken":
            p.clear_poly(((0, 0), (w * 0.30, 0), (w * 0.22, 24), (w * 0.12, 40), (0, 36)))
            p.rect(w * 0.10, 0, w * 0.20, 10, tone[0])
            p.rect(w * 0.06, 10, w * 0.14, 20, tone[0])
        if state == "ruined":
            p.clear_rect(0, 0, w, h)
            p.rect(0, 0, w, h * 0.26, tone[2])
            for i, (x, y, bw, bh) in enumerate((
                (6, h * 0.06, w * 0.24, 16), (w * 0.30, h * 0.02, w * 0.20, 14),
                (w * 0.56, h * 0.08, w * 0.22, 15), (w * 0.14, h * 0.20, w * 0.26, 14),
                (w * 0.48, h * 0.22, w * 0.24, 12), (w * 0.74, h * 0.18, w * 0.16, 13))):
                p.rect(x, y, x + bw, y + bh, tone[1] if i % 2 else tone[0])
                p.rect(x, y, x + bw, y + 3, tone[2])
            p.rect(0, 0, w, h * 0.10, tone[2])
        if state == "debris":
            p.clear_rect(0, 0, w, h)
            for i, (x, y, bw, bh) in enumerate((
                (8, 10, 34, 16), (50, 30, 30, 14), (92, 12, 38, 16),
                (130, 36, 28, 13), (160, 18, 34, 15), (120, 52, 24, 12))):
                p.rect(x, y, x + bw, y + bh, tone[1] if i % 2 else tone[0])
                p.rect(x, y, x + bw, y + 3, tone[2])
            p.rect(30, 44, 40, 50, C["paper2"])
            p.rect(150, 48, 158, 54, C["paper2"])
    else:
        tone = TONE["iron"]
        p.rect(0, 20, w, h - 20, tone[1])
        p.disc(w * 0.5, h - 22, w * 0.5 - 2, tone[1])
        p.disc(w * 0.5, 22, w * 0.5 - 2, tone[1])
        p.rect(0, h - 22, w, h - 14, C["brass"])
        p.rect(0, 22, w, 30, C["brass"])
        p.rect(0, h * 0.44, w, h * 0.56, C["lantern"])
        p.rect(0, h * 0.47, w, h * 0.50, C["ink2"])
        p.rect(w * 0.5 - 2, 30, w * 0.5 + 2, h * 0.44, tone[2])
        if state in ("broken", "ruined"):
            p.disc(w * 0.62, h * 0.66, 9, C["ink2"])
            p.disc(w * 0.62, h * 0.66, 6, INK)
            p.line(w * 0.26, h * 0.34, w * 0.40, h * 0.58, 3, C["brick_dk"])
            p.line(w * 0.40, h * 0.58, w * 0.32, h * 0.72, 3, C["brick_dk"])
            p.rect(0, h * 0.36, w * 0.24, h * 0.42, C["brick_dk"])
        if state == "broken":
            p.clear_poly(((w * 0.58, h), (w, h), (w, h * 0.72), (w * 0.80, h * 0.80), (w * 0.72, h * 0.90)))
            p.rect(w * 0.72, h - 16, w, h - 8, tone[0])
        if state == "ruined":
            p.clear_rect(0, 0, w, h)
            p.rect(0, 0, w, h * 0.30, tone[2])
            p.rect(2, h * 0.12, w * 0.62, h * 0.30, tone[1])
            p.rect(w * 0.22, h * 0.04, w * 0.74, h * 0.18, tone[0])
            p.rect(w * 0.10, h * 0.22, w * 0.16, h * 0.28, C["brass"])
            p.rect(w * 0.58, h * 0.26, w * 0.70, h * 0.30, C["lantern"])
        if state == "debris":
            p.clear_rect(0, 0, w, h)
            p.rect(4, 10, 44, 48, tone[1])
            p.rect(4, 10, 44, 16, C["brass"])
            p.poly(((52, 8), (86, 14), (74, 50), (46, 38)), tone[0])
            p.rect(90, 22, 118, 30, C["lantern"])
            p.rect(96, 44, 112, 52, C["brass"])

    if state not in ("ruined", "debris"):
        # closed 2.4 u outer contour
        p.frame(0, 0, w, h, t, INK)
        p.rect(t, t, w - t, t + 2, tone[2])
    # every cut, hole and silhouette edge gets the mandated closed ink contour
    _outline(p)
    # authored with y = 0 at the top; sprites use a bottom-left pivot, so flip once here
    return p.flip_v()


def _outline(p):
    """Wrap every opaque island of a transparent canvas with a 2-3 px ink border."""
    w, h = p.w, p.h
    src = bytearray(p.buf)
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            i = (y * w + x) * 4
            if src[i + 3]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                j = ((y + dy) * w + (x + dx)) * 4
                if src[j + 3]:
                    p.px(x, y, alpha(INK, 255))
                    break
    # silhouettes that touch the canvas edge (rubble along the ground) get an ink rim there too
    for x in range(w):
        for y in (0, h - 1):
            i = (y * w + x) * 4
            if src[i + 3]:
                p.px(x, y, alpha(INK, 255))
    for y in range(h):
        for x in (0, w - 1):
            i = (y * w + x) * 4
            if src[i + 3]:
                p.px(x, y, alpha(INK, 255))


def write_covers():
    manifest = {}
    for kind in ("wood", "metal", "masonry", "explosive"):
        cells = []
        for state in ("intact", "broken", "ruined", "debris"):
            pic = cover_pic(kind, state)
            name = "cover_%s_%s" % (kind, state)
            pic.save(os.path.join(COVER_DIR, name + ".png"))
            cells.append((name, pic))
        # 512 x 512 atlas, four 256 px cells, bottom aligned with an 8 px margin
        atlas = Pic(512, 512)
        rects = []
        for i, (name, pic) in enumerate(cells):
            cx = (i % 2) * 256
            cy = (1 - i // 2) * 256
            dx = cx + (256 - pic.w) // 2
            dy = cy + 8
            atlas.paste(pic, dx, dy)
            rects.append({
                "name": name,
                "x": dx, "y": dy, "w": pic.w, "h": pic.h,
                "pivot": [0.0, 0.0],
                "ppu": 4,
            })
        atlas.save(os.path.join(COVER_DIR, "cover_atlas_%s.png" % kind))
        manifest[kind] = {
            "page": "cover_atlas_%s.png" % kind,
            "size": [512, 512],
            "cell": [256, 256],
            "cell_origin": "top-left, row-major",
            "pixels_per_unit": 4,
            "collision_size_u": list(COVER[kind][1]),
            "cells": rects,
        }
        with open(os.path.join(COVER_DIR, "cover_atlas_%s.json" % kind), "w") as handle:
            json.dump(manifest[kind], handle, indent=2)
    print("cover: %d sprites + 4 atlas pages" % (4 * 4))


# ---------------------------------------------------------------- previews
def composite(zone, layers=("sky", "far", "mid", "play", "fore", "fx")):
    out = Pic(W, H)
    for layer in layers:
        out.paste(render_env(zone, layer), 0, 0)
    return out


def downsample(pic, k):
    w = pic.w // k
    h = pic.h // k
    out = Pic(w, h)
    for y in range(h):
        for x in range(w):
            colors = {}
            for dy in range(k):
                for dx in range(k):
                    c = pic.get(x * k + dx, y * k + dy)
                    if c[3] < 128:
                        continue
                    key = (c[0], c[1], c[2])
                    colors[key] = colors.get(key, 0) + 1
            if not colors:
                continue
            best = max(colors.items(), key=lambda kv: kv[1])[0]
            out.px(x, y, (best[0], best[1], best[2], 255))
    return out


def write_previews():
    if not os.path.isdir(PREVIEW_DIR):
        os.makedirs(PREVIEW_DIR)
    # 2 columns x 10 rows, each cell 320 x 180, with a 2 px ink gutter
    cell_w, cell_h = 320, 180
    sheet = Pic(cell_w * 2 + 6, (cell_h + 4) * len(ZONES) + 4)
    sheet.rect(0, 0, sheet.w, sheet.h, C["ink"])
    for row, zone in enumerate(ZONES):
        full = downsample(composite(zone), 2)
        mid = downsample(composite(zone, ("sky", "far", "mid", "play")), 2)
        y = 4 + row * (cell_h + 4)
        sheet.paste(full, 2, y)
        sheet.paste(mid, cell_w + 4, y)
    sheet.save(os.path.join(PREVIEW_DIR, "env_zones.png"))

    # covers: 4 kinds x 4 states, each cell 256 x 256
    cw, ch = 256, 256
    cs = Pic(cw * 4 + 10, ch * 4 + 10)
    cs.rect(0, 0, cs.w, cs.h, C["ink2"])
    for row, kind in enumerate(("wood", "metal", "masonry", "explosive")):
        for col, state in enumerate(("intact", "broken", "ruined", "debris")):
            pic = cover_pic(kind, state)
            cs.paste(pic, col * cw + (cw - pic.w) // 2 + 2, row * ch + 4)
    cs.save(os.path.join(PREVIEW_DIR, "cover_states.png"))
    print("previews: env_zones.png / cover_states.png")


# ---------------------------------------------------------------- main
def write_env():
    total = 0
    for zone in ZONES:
        for layer in LAYERS:
            pic = render_env(zone, layer)
            path = os.path.join(ENV_DIR, "env_%s_%s_a.png" % (zone, layer))
            pic.save(path)
            total += 1
    print("env: %d layers (%d zones x %d)" % (total, len(ZONES), len(LAYERS)))


def main(argv):
    what = argv[1] if len(argv) > 1 else "all"
    if what in ("all", "env"):
        write_env()
    if what in ("all", "cover"):
        write_covers()
    if what in ("all", "preview"):
        write_previews()
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
