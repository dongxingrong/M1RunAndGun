#!/usr/bin/env python3
"""M7 P2 final sprite generator (GGC-Art v1.0).

Continues the M6 batch with the remaining P2 assets:

  * player   75 frames  idle/walk/run/fire/reload/crouch/hurt/death/climb/hang/dash
                        + fire_d0..fire_d7 (8 aim directions x 3 recoil frames)
  * spy      22 frames  (Knifer: dark green trench coat, low flat cap, knife)
  * ijaspy   22 frames  (EliteGunner: deep green, brass collar tabs, rifle)
  * puppet   22 frames  (stage 1 melee, grey-blue uniform + bat)
  * ija      22 frames  (stage 1 gunner, khaki uniform + rifle)
  * dog      20 frames  320 x 192
  * boss     30 frames  (THE BUTCHER, 448 x 448)
  * weapon    4 files   128 x 64  mauser / mp18 / arisa / molotov (32 x 16 u)
  * vfx      15 frames  blood 3 / muzzle 3 / spark 3 / explosion 6  (128 px cells)

No PIL / numpy in the build image, so this file carries its own scanline rasteriser:
convex primitives only (capsule / rotated ellipse / polygon), flat palette colours,
ink outline produced by dilating each primitive and painting colours on top, no
anti-aliasing (the 3x supersample is resolved with a hard majority vote, so every
output pixel keeps an exact palette colour).

Contract (spec 3.1 / 7.2):
  * canvases 320x320 (player, grunts), 448x448 (boss), 320x192 (dog), 128x128 (vfx)
  * bottom padding 32 px  ->  pivot (0.5, 0.100) / (0.5, 0.071) / (0.5, 0.167)
  * PPU 4, one PNG per frame, file name == frame name, no gaps in the index
  * outline ink #14100E, 2.4 u; structure line 1.4 u; detail line 0.9 u

Usage:
  python3 Tools/gen_final_art.py            # write every frame
  python3 Tools/gen_final_art.py player     # only one unit (player/puppet/ija/dog/boss/vfx)
"""

import math
import os
import struct
import sys
import zlib

SS = 3                 # supersample factor (hard-edge majority downsample)
PPU = 4.0              # pixels per design unit
OUTLINE = 2.4          # u, spec 2.2
STRUCT = 1.4           # u
DETAIL = 0.9           # u
PAD = 32               # px bottom padding

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
CHAR_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Char")
VFX_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "VFX")
WEAPON_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Weapon")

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
COLBYTES = {v: bytes(v) for v in C.values()}
ONES = b"\x01"

# ---------------------------------------------------------------- rasteriser


class Canvas(object):
    """RGB buffer + coverage mask, both at supersampled resolution."""

    __slots__ = ("w", "h", "rgb", "msk")

    def __init__(self, w, h):
        self.w = w
        self.h = h
        self.rgb = bytearray(w * h * 3)
        self.msk = bytearray(w * h)

    def span(self, y, x0, x1, color):
        if y < 0 or y >= self.h:
            return
        i0 = int(math.ceil(x0 - 0.5))
        i1 = int(math.floor(x1 - 0.5))
        if i0 < 0:
            i0 = 0
        if i1 >= self.w:
            i1 = self.w - 1
        if i1 < i0:
            return
        n = i1 - i0 + 1
        o = y * self.w + i0
        self.rgb[o * 3:o * 3 + n * 3] = COLBYTES[color] * n
        self.msk[o:o + n] = ONES * n

    def fill(self, geom, color):
        kind = geom[0]
        if kind == "cap":
            self._cap(geom[1], geom[2], geom[3], geom[4], geom[5], color)
        elif kind == "ell":
            self._ell(geom[1], geom[2], geom[3], geom[4], geom[5], color)
        else:
            self._poly(geom[1], color)

    # -- primitives ----------------------------------------------------
    def _cap(self, ax, ay, bx, by, r, color):
        if r <= 0.0:
            return
        dx = bx - ax
        dy = by - ay
        length = math.hypot(dx, dy)
        if length < 1e-6:
            self._ell(ax, ay, r, r, 0.0, color)
            return
        nx = -dy / length * r
        ny = dx / length * r
        self._poly(((ax + nx, ay + ny), (bx + nx, by + ny),
                    (bx - nx, by - ny), (ax - nx, ay - ny)), color)
        self._ell(ax, ay, r, r, 0.0, color)
        self._ell(bx, by, r, r, 0.0, color)

    def _ell(self, cx, cy, rx, ry, deg, color):
        if rx <= 0.0 or ry <= 0.0:
            return
        if abs(deg) < 1e-6:
            y0 = max(0, int(math.floor(cy - ry)))
            y1 = min(self.h - 1, int(math.ceil(cy + ry)))
            for y in range(y0, y1 + 1):
                dy = (y + 0.5 - cy) / ry
                if dy < -1.0 or dy > 1.0:
                    continue
                hw = rx * math.sqrt(max(0.0, 1.0 - dy * dy))
                self.span(y, cx - hw, cx + hw, color)
            return
        a = math.cos(math.radians(deg))
        b = math.sin(math.radians(deg))
        qa = a * a / (rx * rx) + b * b / (ry * ry)
        ex = math.hypot(rx * a, ry * b)
        ey = math.hypot(rx * b, ry * a)
        y0 = max(0, int(math.floor(cy - ey)))
        y1 = min(self.h - 1, int(math.ceil(cy + ey)))
        for y in range(y0, y1 + 1):
            v = y + 0.5 - cy
            qb = 2.0 * v * (a * b / (rx * rx) - a * b / (ry * ry))
            qc = v * v * (b * b / (rx * rx) + a * a / (ry * ry)) - 1.0
            disc = qb * qb - 4.0 * qa * qc
            if disc < 0.0:
                continue
            sq = math.sqrt(disc)
            self.span(y, cx + (-qb - sq) / (2.0 * qa), cx + (-qb + sq) / (2.0 * qa), color)

    def _poly(self, pts, color):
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
                self.span(y, xs[i], xs[i + 1], color)


def expand(geom, grow):
    """Minkowski sum with a disc of radius `grow` (dilation distributes over union)."""
    if grow <= 0.0:
        return (geom,)
    if geom[0] == "cap":
        return (("cap", geom[1], geom[2], geom[3], geom[4], geom[5] + grow),)
    if geom[0] == "ell":
        return (("ell", geom[1], geom[2], geom[3] + grow, geom[4] + grow, geom[5]),)
    pts = geom[1]
    out = [("poly", pts)]
    for i in range(len(pts)):
        ax, ay = pts[i]
        bx, by = pts[(i + 1) % len(pts)]
        out.append(("cap", ax, ay, bx, by, grow))
    return tuple(out)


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
    with open(path, "wb") as handle:
        handle.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr)
                     + chunk(b"IDAT", data) + chunk(b"IEND", b""))


def postprocess(rgba, w, h):
    """Close single pixel holes and force the ink contour to be continuous (spec 2.2)."""
    ink = C["ink"]
    alpha = bytearray(w * h)
    for i in range(w * h):
        alpha[i] = 1 if rgba[i * 4 + 3] else 0

    # 1) fill pinholes: transparent with >= 3 opaque orthogonal neighbours
    fill = []
    for y in range(h):
        for x in range(w):
            i = y * w + x
            if alpha[i]:
                continue
            n = 0
            counts = {}
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and alpha[ny * w + nx]:
                    n += 1
                    j = (ny * w + nx) * 4
                    key = (rgba[j], rgba[j + 1], rgba[j + 2])
                    counts[key] = counts.get(key, 0) + 1
            if n >= 3:
                best = max(counts.items(), key=lambda kv: kv[1])[0]
                fill.append((i, best))
    for i, color in fill:
        rgba[i * 4] = color[0]
        rgba[i * 4 + 1] = color[1]
        rgba[i * 4 + 2] = color[2]
        rgba[i * 4 + 3] = 255
        alpha[i] = 1

    # 2) every boundary pixel of the silhouette becomes ink
    edge = []
    for y in range(h):
        for x in range(w):
            i = y * w + x
            if not alpha[i]:
                continue
            j = i * 4
            if rgba[j] == ink[0] and rgba[j + 1] == ink[1] and rgba[j + 2] == ink[2]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if not (0 <= nx < w and 0 <= ny < h) or not alpha[ny * w + nx]:
                    edge.append(i)
                    break
    for i in edge:
        rgba[i * 4] = ink[0]
        rgba[i * 4 + 1] = ink[1]
        rgba[i * 4 + 2] = ink[2]
    return rgba


def downsample(cv, w, h):
    """3x3 majority vote -> hard alpha, exact palette colour, no feathering."""
    out = bytearray(w * h * 4)
    need = (SS * SS) // 2 + 1
    ink_key = C["ink"]
    for y in range(h):
        for x in range(w):
            best = None
            best_n = 0
            seen = {}
            covered = 0
            for dy in range(SS):
                base = (y * SS + dy) * cv.w + x * SS
                for dx in range(SS):
                    i = base + dx
                    if not cv.msk[i]:
                        continue
                    covered += 1
                    j = i * 3
                    key = (cv.rgb[j], cv.rgb[j + 1], cv.rgb[j + 2])
                    n = seen.get(key, 0) + 1
                    seen[key] = n
                    if n > best_n:
                        best_n = n
                        best = key
            # edge block: always resolve to ink so the outline stays closed (spec 2.2)
            if covered and covered < SS * SS and ink_key in seen:
                best = ink_key
                best_n = seen[ink_key]
            if best is not None and (best is ink_key or best_n >= need):
                o = (y * w + x) * 4
                out[o] = best[0]
                out[o + 1] = best[1]
                out[o + 2] = best[2]
                out[o + 3] = 255
    return postprocess(out, w, h)


# ---------------------------------------------------------------- geometry helpers


def rot_pt(px, py, cx, cy, deg):
    if not deg:
        return px, py
    a = math.radians(deg)
    c = math.cos(a)
    s = math.sin(a)
    dx = px - cx
    dy = py - cy
    return cx + dx * c - dy * s, cy + dx * s + dy * c


def ik2(sx, sy, tx, ty, l1, l2, bend):
    """Two bone IK, returns (elbow, end)."""
    dx = tx - sx
    dy = ty - sy
    dist = math.hypot(dx, dy)
    limit = l1 + l2 - 0.05
    if dist > limit:
        k = limit / dist
        dx *= k
        dy *= k
        dist = limit
    low = abs(l1 - l2) + 0.05
    if dist < low:
        dist = low
        if abs(dx) + abs(dy) < 1e-6:
            dx, dy = 0.0, -1.0
        k = dist / max(1e-6, math.hypot(tx - sx, ty - sy))
        tx = sx + (tx - sx) * k
        ty = sy + (ty - sy) * k
        dx = tx - sx
        dy = ty - sy
    ux = dx / dist
    uy = dy / dist
    a = (l1 * l1 - l2 * l2 + dist * dist) / (2.0 * dist)
    h = math.sqrt(max(0.0, l1 * l1 - a * a))
    ex = sx + ux * a - uy * h * bend
    ey = sy + uy * a + ux * h * bend
    return (ex, ey), (sx + ux * dist, sy + uy * dist)


class Emit(object):
    """Collects body shapes (ink + fill) and detail lines (ink only) in design units."""

    def __init__(self, tf=None):
        self.body = []
        self.detail = []
        self.tf = tf

    def _m(self, geom):
        if self.tf is None:
            return geom
        f = self.tf
        if geom[0] == "cap":
            ax, ay = f(geom[1], geom[2])
            bx, by = f(geom[3], geom[4])
            return ("cap", ax, ay, bx, by, geom[5])
        if geom[0] == "ell":
            cx, cy = f(geom[1], geom[2])
            return ("ell", cx, cy, geom[3], geom[4], geom[5])
        return ("poly", tuple(f(x, y) for (x, y) in geom[1]))

    def add(self, geom, color, detail=False):
        (self.detail if detail else self.body).append((self._m(geom), color))

    def cap(self, ax, ay, bx, by, r, color, detail=False):
        self.add(("cap", ax, ay, bx, by, r), color, detail)

    def ell(self, cx, cy, rx, ry, color, deg=0.0, detail=False):
        self.add(("ell", cx, cy, rx, ry, deg), color, detail)

    def poly(self, pts, color, detail=False):
        self.add(("poly", tuple(pts)), color, detail)


# ---------------------------------------------------------------- unit metrics

RATIO = {
    "hero": dict(hip=0.461, knee=0.242, ankle=0.041, shoulder=0.727, neck=0.766,
                 head_cy=0.842, head_r=0.079, hip_half=0.070, shoulder_half=0.116,
                 torso_r=0.098, thigh_r=0.045, shin_r=0.037, arm_r=0.033,
                 upper=0.150, fore=0.142, foot=0.062),
    "grunt": dict(hip=0.452, knee=0.238, ankle=0.040, shoulder=0.720, neck=0.760,
                  head_cy=0.862, head_r=0.072, hip_half=0.084, shoulder_half=0.128,
                  torso_r=0.112, thigh_r=0.055, shin_r=0.043, arm_r=0.036,
                  upper=0.145, fore=0.140, foot=0.074),
    "boss": dict(hip=0.430, knee=0.228, ankle=0.034, shoulder=0.720, neck=0.760,
                 head_cy=0.845, head_r=0.073, hip_half=0.098, shoulder_half=0.155,
                 torso_r=0.130, thigh_r=0.064, shin_r=0.050, arm_r=0.042,
                 upper=0.140, fore=0.136, foot=0.078),
}

UNIT = {
    "player": dict(style="hero", h=64.0, canvas=(320, 320)),
    "puppet": dict(style="grunt", h=56.0, canvas=(320, 320)),
    "spy": dict(style="grunt", h=56.0, canvas=(320, 320)),
    "ija": dict(style="grunt", h=58.0, canvas=(320, 320)),
    "ijaspy": dict(style="grunt", h=58.0, canvas=(320, 320)),
    "boss": dict(style="boss", h=96.0, canvas=(448, 448)),
    "dog": dict(style="dog", h=26.0, canvas=(320, 192)),
}

HAT_TOP = {"player": 63.9, "puppet": 55.8, "spy": 55.8, "ija": 57.8, "ijaspy": 57.8, "boss": 93.8}

for _u in UNIT.values():
    # the ink ring is drawn outside the fill, so the fill is shrunk by one ring per side
    _u["k"] = (_u["h"] - 2.0 * OUTLINE) / _u["h"]


def dims(unit):
    spec = UNIT[unit]
    h = spec["h"]
    d = {k: v * h for k, v in RATIO[spec["style"]].items()}
    d["h"] = h
    d["hat_top"] = HAT_TOP[unit]
    return d


# ---------------------------------------------------------------- poses


def base_pose(unit):
    d = dims(unit)
    return dict(lean=0.0, bob=0.0, drop=0.0, head=0.0, scarf=0.0, coat=0.0,
                feet=[(-d["hip_half"] * 0.72, d["ankle"]), (d["hip_half"] * 0.72, d["ankle"])],
                hands=[(d["shoulder_half"] * 0.62, d["shoulder"] - 0.20 * d["h"]),
                       (d["shoulder_half"] * 0.45, d["shoulder"] - 0.19 * d["h"])],
                hands_swap=False, wf=0.0, wf_off=(0.0, 0.0), extra=None)


def pose_player(action, i, n):
    d = dims("player")
    p = base_pose("player")
    ph = 2.0 * math.pi * i / max(1, n)
    s = math.sin(ph)
    p["feet"] = [(-4.3, 2.6), (4.3, 2.6)]
    p["hands"] = [(5.5, 35.4), (4.2, 34.5)]

    if action == "idle":
        p["bob"] = 1.0 * s + 0.2
        p["head"] = 0.35 * s
        p["scarf"] = s * 1.7
        p["hands"] = [(5.5, 35.4 + 0.4 * s), (4.2, 34.5 + 0.35 * s)]
    elif action == "walk":
        for k, off in ((0, 0.0), (1, math.pi)):
            q = ph + off
            p["feet"][k] = (3.5 * math.cos(q), 2.6 + 2.1 * max(0.0, math.sin(q)))
        p["bob"] = 0.85 * abs(s)
        p["lean"] = 3.0
        p["coat"] = 0.35
        p["scarf"] = 2.4 * math.sin(ph * 2.0)
        p["hands"] = [(5.3, 35.2), (4.2, 34.5)]
    elif action == "run":
        for k, off in ((0, 0.0), (1, math.pi)):
            q = ph + off
            p["feet"][k] = (7.0 * math.cos(q), 2.6 + 4.4 * max(0.0, math.sin(q)))
        p["bob"] = 1.5 * abs(s) - 0.4
        p["lean"] = 9.0
        p["coat"] = 0.75
        p["scarf"] = -6.5 + 1.6 * s
        p["head"] = 1.5
        p["hands"] = [(5.0, 34.6 + 0.8 * s), (4.2, 34.0 + 0.7 * s)]
    elif action.startswith("fire_d"):
        # 8-direction fire torso: the arms re-grip around the engine's hand_r pivot (4, 34) and
        # point the two-handed hold along the aim vector. Directions with a negative x are built
        # mirrored through tf_for so the head, coat and scarf all face the shot.
        ang = math.radians(int(action[6:]) * 45.0)
        ax = math.cos(ang)
        ay = math.sin(ang)
        if ax < 0.0:
            ax = -ax
            p["mirror"] = True
        recoil = (0.4, 2.2, 0.9)[min(i, 2)]
        gx = 4.0
        gy = 34.4
        # support hand reaches along the barrel, trigger hand stays on the grip; vertical aims
        # pull the hold together (the shoulders cannot reach far forward at chest height)
        reach = 6.4 if abs(ay) < 0.70 else 3.4
        p["hands"] = [(gx + ax * (reach - 0.5 * recoil), gy + ay * (reach - 0.5 * recoil)),
                      (gx + ax * 0.8, gy + ay * 0.8)]
        p["lean"] = -6.0 * ay - 1.2 - 2.6 * recoil
        p["bob"] = -0.25 * recoil
        p["head"] = -2.5 * ay - 1.2 * recoil
        p["scarf"] = -2.0 - 2.5 * recoil
        p["feet"] = [(-4.0, 2.6), (3.1, 2.6)]
    elif action == "fire":
        recoil = (0.4, 2.2, 0.9)[min(i, 2)]
        p["lean"] = -1.2 - 2.6 * recoil
        p["bob"] = -0.25 * recoil
        p["hands"] = [(5.5 - 0.30 * recoil, 35.4 + 0.55 * recoil),
                      (4.2 - 0.30 * recoil, 34.5 + 0.50 * recoil)]
        p["head"] = -1.2 * recoil
        p["scarf"] = -2.0 - 2.5 * recoil
        p["feet"] = [(-4.0, 2.6), (3.1, 2.6)]
    elif action == "reload":
        drop = (0.0, 1.4, 2.2, 1.0)[min(i, 3)]
        p["lean"] = 3.0 + drop
        p["hands"] = [(2.2, 35.4 - 1.6 * drop), (4.2, 34.5 - 1.3 * drop)]
        p["head"] = -2.0 * drop
        p["bob"] = -0.35 * drop
        p["feet"] = [(-3.6, 2.6), (3.4, 2.6)]
    elif action == "crouch":
        k = 1.0 if i == 1 else 0.85
        p["drop"] = 16.0 * k
        p["lean"] = 11.0 * k
        p["bob"] = 0.4 if i == 1 else 0.0
        p["feet"] = [(-4.4, 2.6), (4.4, 2.6)]
        p["hands"] = [(5.2, 34.0 - 6.4 * k), (4.2, 33.2 - 6.4 * k)]
        p["head"] = 1.0
    elif action == "hurt":
        p["lean"] = -13.0 - 2.0 * i
        p["bob"] = -0.5
        p["head"] = -6.0
        p["hands"] = [(6.6, 37.4), (3.0, 36.6)]
        p["feet"] = [(-4.6, 2.6), (4.2, 2.6)]
        p["scarf"] = -5.0
    elif action == "death":
        fall = (0.10, 0.26, 0.46, 0.64, 0.79, 0.90, 0.97, 1.0)[min(i, 7)]
        p["wf"] = -86.0 * fall
        p["wf_off"] = (-3.2 * fall, -0.29 * 64.0 * fall)
        p["wf_pivot"] = (0.0, 0.45 * 64.0 * fall)
        p["lean"] = -6.0 * (1.0 - fall) - 2.0
        p["hands"] = [(6.4 - 2.0 * fall, 34.0 - 6.0 * fall), (4.0, 33.0 - 5.0 * fall)]
        p["feet"] = [(-4.2 + 2.0 * fall, 2.6 + 1.4 * fall), (3.4, 2.6 + 1.0 * fall)]
        p["head"] = -4.0 * (1.0 - fall)
        p["scarf"] = -3.0
    elif action == "climb":
        p["lean"] = 4.0
        up = 1.0 if (i % 2) else 0.0
        p["hands"] = [(9.4, 57.0 + 2.6 * up), (7.0, 60.4 - 2.6 * up)]
        p["feet"] = [(-2.6, 4.0 + 3.0 * (1.0 - up)), (2.8, 3.0 + 3.0 * up)]
        p["bob"] = 0.6 * up
        p["scarf"] = -4.0
    elif action == "hang":
        p["lean"] = 2.0
        p["hands"] = [(9.0, 60.0 + 0.8 * i), (7.4, 62.0 - 0.8 * i)]
        p["feet"] = [(-2.2, 1.4 + 0.8 * i), (2.4, 1.0 + 0.8 * i)]
        p["scarf"] = -3.0
        p["bob"] = 0.3
    elif action == "dash":
        if i == 0:
            p["lean"] = 26.0
            p["bob"] = -1.4
            p["feet"] = [(-8.0, 4.2), (5.4, 2.6)]
            p["hands"] = [(6.8, 31.0), (4.4, 30.0)]
        else:
            p["lean"] = 30.0
            p["bob"] = -6.0
            p["drop"] = 6.0
            p["wf"] = 0.0
            p["feet"] = [(-6.4, 8.0), (4.0, 6.0)]
            p["hands"] = [(7.2, 27.0), (5.0, 26.0)]
        p["coat"] = 1.0
        p["scarf"] = -7.0
    return p


def pose_grunt(unit, action, i, n):
    p = base_pose(unit)
    h = dims(unit)["h"]
    ph = 2.0 * math.pi * i / max(1, n)
    s = math.sin(ph)
    p["feet"] = [(-0.10 * h, 0.040 * h), (0.10 * h, 0.040 * h)]
    p["hands"] = [(0.11 * h, 0.56 * h), (0.07 * h, 0.55 * h)]

    if action == "idle":
        p["bob"] = 0.5 * s + 0.2
        p["head"] = 0.4 * s
        p["hands"] = [(0.11 * h, 0.56 * h + 0.35 * s), (0.07 * h, 0.55 * h + 0.3 * s)]
    elif action == "walk":
        for k, off in ((0, 0.0), (1, math.pi)):
            q = ph + off
            p["feet"][k] = (0.062 * h * math.cos(q), 0.040 * h + 0.036 * h * max(0.0, math.sin(q)))
        p["bob"] = 0.045 * h * abs(s)
        p["lean"] = 2.0
        p["head"] = 1.0 * s
    elif action == "fire":
        recoil = (0.35, 1.6, 0.7)[min(i, 2)]
        p["lean"] = -0.8 - 2.0 * recoil
        p["hands"] = [(0.145 * h - 0.02 * recoil, 0.545 * h + 0.012 * recoil),
                      (0.085 * h - 0.02 * recoil, 0.520 * h + 0.010 * recoil)]
        p["head"] = -1.0 * recoil
        p["feet"] = [(-0.115 * h, 0.040 * h), (0.095 * h, 0.040 * h)]
    elif action == "hurt":
        p["lean"] = -11.0 - 2.0 * i
        p["head"] = -7.0
        p["hands"] = [(0.145 * h, 0.60 * h), (0.04 * h, 0.585 * h)]
        p["feet"] = [(-0.115 * h, 0.040 * h), (0.12 * h, 0.040 * h)]
    elif action == "death":
        fall = (0.12, 0.34, 0.58, 0.78, 1.0)[min(i, 4)]
        hh = dims(unit)["h"]
        p["wf"] = -85.0 * fall
        p["wf_off"] = (-0.05 * hh * fall, -0.29 * hh * fall)
        p["wf_pivot"] = (0.0, 0.45 * hh * fall)
        p["lean"] = -5.0 * (1.0 - fall)
        p["hands"] = [(0.14 * h, 0.55 * h - 0.06 * h * fall), (0.05 * h, 0.54 * h)]
        p["feet"] = [(-0.11 * h, 0.040 * h + 0.03 * h * fall), (0.09 * h, 0.040 * h)]
    elif action == "crouch":
        k = 1.0 if i == 1 else 0.86
        p["drop"] = 0.20 * h * k
        p["lean"] = 10.0 * k
        p["feet"] = [(-0.13 * h, 0.040 * h), (0.13 * h, 0.040 * h)]
        p["hands"] = [(0.12 * h, 0.55 * h - 0.10 * h * k), (0.07 * h, 0.545 * h - 0.10 * h * k)]
    return p


def pose_boss(action, i, n):
    d = dims("boss")
    p = base_pose("boss")
    ph = 2.0 * math.pi * i / max(1, n)
    s = math.sin(ph)
    p["feet"] = [(-0.10 * d["h"], d["ankle"]), (0.10 * d["h"], d["ankle"])]
    p["hands"] = [(0.13 * d["h"], 0.55 * d["h"]), (0.09 * d["h"], 0.54 * d["h"])]

    if action == "idle":
        p["bob"] = 0.9 * s + 0.5
        p["head"] = 0.5 * s
        p["hands"] = [(0.135 * d["h"], 0.545 * d["h"] + 0.9 * s), (0.09 * d["h"], 0.535 * d["h"] + 0.8 * s)]
    elif action == "walk":
        for k, off in ((0, 0.0), (1, math.pi)):
            q = ph + off
            p["feet"][k] = (0.075 * d["h"] * math.cos(q), d["ankle"] + 0.028 * d["h"] * max(0.0, math.sin(q)))
        p["bob"] = 0.022 * d["h"] * abs(s)
        p["lean"] = 4.0
        p["head"] = 1.2 * s
        p["hands"] = [(0.14 * d["h"], 0.55 * d["h"]), (0.09 * d["h"], 0.54 * d["h"])]
    elif action == "fire":
        wind = (1.0, 0.0, -1.0, -0.4)[min(i, 3)]
        p["lean"] = 8.0 * wind
        p["hands"] = [(0.17 * d["h"] + 0.02 * d["h"] * wind, 0.62 * d["h"] + 0.05 * d["h"] * wind),
                      (0.10 * d["h"], 0.50 * d["h"])]
        p["head"] = 2.0 * wind
        p["bob"] = -0.011 * d["h"] * abs(wind)
        p["feet"] = [(-0.115 * d["h"], d["ankle"]), (0.10 * d["h"], d["ankle"])]
    elif action == "hurt":
        p["lean"] = -12.0 - 2.5 * i
        p["head"] = -7.0
        p["hands"] = [(0.16 * d["h"], 0.58 * d["h"]), (0.05 * d["h"], 0.575 * d["h"])]
        p["feet"] = [(-0.12 * d["h"], d["ankle"]), (0.11 * d["h"], d["ankle"])]
    elif action == "death":
        fall = (0.08, 0.20, 0.36, 0.52, 0.68, 0.82, 0.93, 1.0)[min(i, 7)]
        p["wf"] = -84.0 * fall
        p["wf_off"] = (-0.05 * 96.0 * fall, -0.29 * 96.0 * fall)
        p["wf_pivot"] = (0.0, 0.45 * 96.0 * fall)
        p["lean"] = -4.0 * (1.0 - fall)
        p["hands"] = [(0.15 * d["h"], 0.55 * d["h"] - 0.05 * d["h"] * fall), (0.05 * d["h"], 0.54 * d["h"])]
        p["feet"] = [(-0.10 * d["h"], d["ankle"] + 0.02 * d["h"] * fall), (0.09 * d["h"], d["ankle"])]
    elif action == "roar":
        k = (0.35, 0.85, 1.0, 0.6)[min(i, 3)]
        p["lean"] = -10.0 * k
        p["head"] = -6.0 * k
        p["hands"] = [(0.21 * d["h"], 0.72 * d["h"] + 0.05 * d["h"] * k),
                      (0.15 * d["h"], 0.70 * d["h"] + 0.04 * d["h"] * k)]
        p["bob"] = 0.6 * k
        p["feet"] = [(-0.125 * d["h"], d["ankle"]), (0.115 * d["h"], d["ankle"])]
    return p


# ---------------------------------------------------------------- character build

STYLE = {
    "player": dict(base=C["p_base"], lt=C["p_lt"], dk=C["p_dk"], hat=C["p_dk"],
                   hat_lt=C["p_lt"], band=C["crimson"], accent=C["crimson"],
                   accent_lt=C["blood_lt"], boot=C["ink2"], glove=C["ink2"],
                   metal=C["iron"], trim=C["brass"], gun=False, bat=False,
                   helmet="fedora", coat=True),
    "puppet": dict(base=C["u_base"], lt=C["u_lt"], dk=C["u_dk"], hat=C["u_lt"],
                   hat_lt=C["u_base"], band=C["brass"], accent=C["brass"],
                   accent_lt=C["paper2"], boot=C["ink2"], glove=C["ink2"],
                   metal=C["iron"], trim=C["brass"], gun=False, bat=True,
                   helmet="dome", coat=False),
    "ija": dict(base=C["ija_base"], lt=C["ija_lt"], dk=C["ija_dk"], hat=C["iron"],
                hat_lt=C["u_lt"], band=C["crimson"], accent=C["crimson"],
                accent_lt=C["blood_lt"], boot=C["ink2"], glove=C["ink2"],
                metal=C["iron"], trim=C["brass"], gun=True, bat=False,
                helmet="steel", coat=False),
    "spy": dict(base=C["spy_base"], lt=C["spy_lt"], dk=C["spy_dk"], hat=C["spy_dk"],
                hat_lt=C["spy_lt"], band=C["brass"], accent=C["brass"],
                accent_lt=C["paper2"], boot=C["ink2"], glove=C["ink2"],
                metal=C["iron"], trim=C["brass"], gun=False, bat=False, knife=True,
                helmet="cap", coat=True),
    "ijaspy": dict(base=C["ijaspy_base"], lt=C["ijaspy_lt"], dk=C["ijaspy_dk"], hat=C["ijaspy_dk"],
                   hat_lt=C["ijaspy_lt"], band=C["brass"], accent=C["brass"],
                   accent_lt=C["paper2"], boot=C["ink2"], glove=C["ink2"],
                   metal=C["iron"], trim=C["brass"], gun=True, bat=False, knife=False,
                   helmet="cap", coat=True),
    "boss": dict(base=C["boss_base"], lt=C["boss_lt"], dk=C["boss_dk"], hat=C["ink2"],
                 hat_lt=C["ink"], band=C["brass"], accent=C["blood"],
                 accent_lt=C["blood_lt"], boot=C["ink2"], glove=C["skin_dk"],
                 metal=C["iron"], trim=C["brass"], gun=False, bat=False,
                 helmet="homburg", coat=False),
}


def tf_for(p):
    deg = p["wf"]
    ox, oy = p["wf_off"]
    base = None
    if deg or ox != 0.0 or oy != 0.0:
        if not deg:
            base = lambda x, y: (x + ox, y + oy)
        else:
            a = math.radians(deg)
            c = math.cos(a)
            s = math.sin(a)
            pvx, pvy = p.get("wf_pivot", (0.0, 0.0))

            def base(x, y):
                dx = x - pvx
                dy = y - pvy
                return (dx * c - dy * s + pvx + ox, dx * s + dy * c + pvy + oy)

    if p.get("mirror"):
        # aim directions that point left are drawn as a mirrored right-hand pose
        if base is None:
            return lambda x, y: (-x, y)
        return lambda x, y: (-base(x, y)[0], base(x, y)[1])
    return base


SEAM = 0.50   # u, structure line half width (1.0 u total)


def draw_leg(e, hip, foot, l1, l2, r1, r2, color, boot, ankle_y, foot_len, sole, seam=True):
    knee, end = ik2(hip[0], hip[1], foot[0], foot[1], l1, l2, 1.0)
    boot_r = ankle_y * 0.62
    toe = (end[0] + foot_len, end[1] - ankle_y * 0.38)
    heel = (end[0] - foot_len * 0.16, end[1] - ankle_y * 0.20)
    if seam:
        e.cap(hip[0], hip[1], knee[0], knee[1], r1 + SEAM, C["ink"])
        e.cap(knee[0], knee[1], end[0], end[1], r2 + SEAM, C["ink"])
        e.cap(heel[0], heel[1], toe[0], toe[1], boot_r + SEAM, C["ink"])
    e.cap(hip[0], hip[1], knee[0], knee[1], r1, color)
    e.cap(knee[0], knee[1], end[0], end[1], r2, color)
    e.cap(heel[0], heel[1], toe[0], toe[1], boot_r, boot)
    e.cap(heel[0], heel[1] + boot_r * 0.42, toe[0], toe[1] + boot_r * 0.30,
          boot_r * 0.30, sole, detail=True)


def draw_arm(e, sh, hand, l1, l2, bend, r, color, hand_color, seam=True, hand_r=None):
    elbow, end = ik2(sh[0], sh[1], hand[0], hand[1], l1, l2, bend)
    hr = hand_r if hand_r else r * 0.92
    if seam:
        e.cap(sh[0], sh[1], elbow[0], elbow[1], r + SEAM, C["ink"])
        e.cap(elbow[0], elbow[1], end[0], end[1], r * 0.86 + SEAM, C["ink"])
        e.ell(end[0], end[1], hr + SEAM, hr + SEAM, C["ink"])
    e.cap(sh[0], sh[1], elbow[0], elbow[1], r, color)
    e.cap(elbow[0], elbow[1], end[0], end[1], r * 0.86, color)
    e.ell(end[0], end[1], hr, hr, hand_color)
    # cuff structure line
    dx = end[0] - elbow[0]
    dy = end[1] - elbow[1]
    dl = math.hypot(dx, dy) or 1.0
    cx = end[0] - dx / dl * r * 1.25
    cy = end[1] - dy / dl * r * 1.25
    e.cap(cx - dy / dl * r * 0.8, cy + dx / dl * r * 0.8,
          cx + dy / dl * r * 0.8, cy - dx / dl * r * 0.8, r * 0.22, C["ink"], detail=True)
    return elbow, end


def build_human(unit, action, i, n):
    cfg = dims(unit)
    st = STYLE[unit]
    if unit == "player":
        p = pose_player(action, i, n)
    elif unit == "boss":
        p = pose_boss(action, i, n)
    else:
        p = pose_grunt(unit, action, i, n)

    e = Emit(tf_for(p))
    h = cfg["h"]
    hip_y = cfg["hip"]
    dy = p["bob"] - p["drop"]

    def up(x, y):
        rx, ry = rot_pt(x, y, 0.0, hip_y, p["lean"])
        return rx, ry + dy

    neck_base = cfg["neck"]

    def hp(x, y):
        rx, ry = rot_pt(x, y, 0.0, neck_base, p["head"])
        return up(rx, ry)

    hip_l = up(-cfg["hip_half"], hip_y)
    hip_r = up(cfg["hip_half"], hip_y)
    sh_l = up(-cfg["shoulder_half"], cfg["shoulder"])
    sh_r = up(cfg["shoulder_half"], cfg["shoulder"])
    hip_mid = up(0.0, hip_y)
    chest = up(0.0, cfg["shoulder"])
    torso_r = cfg["torso_r"]

    # axis used by every torso shading inset
    ax = chest[0] - hip_mid[0]
    ay = chest[1] - hip_mid[1]
    alen = math.hypot(ax, ay) or 1.0
    nx, ny = -ay / alen, ax / alen

    l1 = cfg["hip"] - cfg["knee"]
    l2 = cfg["knee"] - cfg["ankle"]
    foot_len = cfg["foot"]

    # ---- far leg
    draw_leg(e, hip_l, p["feet"][0], l1, l2, cfg["thigh_r"], cfg["shin_r"] * 0.94,
             st["dk"], st["boot"], cfg["ankle"], foot_len, st["hat_lt"])

    # ---- far arm
    draw_arm(e, sh_l, p["hands"][0], cfg["upper"], cfg["fore"], -1.0,
             cfg["arm_r"] * 0.92, st["dk"], st["glove"], seam=False)

    # ---- coat / apron mass behind the hips
    if st["coat"]:
        flare = 0.6 + 2.2 * p["coat"]
        hem = hip_y - 0.135 * h
        e.poly([(-torso_r * 1.00, hip_y + 0.030 * h), (torso_r * 1.00, hip_y + 0.030 * h),
                (torso_r * 1.16 + flare, hem), (-torso_r * 1.16 - flare * 1.15, hem)],
               st["base"])
        # back flap reads as the coat tail, wider when running
        e.poly([(-torso_r * 0.96, hip_y + 0.024 * h), (-torso_r * 0.02, hip_y + 0.024 * h),
                (-torso_r * 0.36 - flare * 0.9, hem - 0.010 * h), (-torso_r * 1.24 - flare * 1.25, hem - 0.010 * h)],
               st["dk"])
        e.poly([(-torso_r * 1.10 - flare * 1.10, hem + 0.008 * h), (torso_r * 1.12 + flare, hem + 0.008 * h),
                (torso_r * 1.10 + flare, hem - 0.006 * h), (-torso_r * 1.08 - flare * 1.08, hem - 0.006 * h)],
               st["dk"])

    # ---- torso: hip -> pinched waist -> chest, so the silhouette is not a bell
    waist = up(0.0, hip_y + 0.150 * h)
    chest_lo = up(0.0, cfg["shoulder"] - 0.085 * h)
    r_hip = torso_r * 0.94
    r_waist = torso_r * 0.83
    e.cap(hip_mid[0], hip_mid[1], waist[0], waist[1], r_hip, st["base"])
    e.cap(waist[0], waist[1], chest_lo[0], chest_lo[1], r_waist, st["base"])
    e.cap(chest_lo[0], chest_lo[1], chest[0], chest[1] + 0.012 * h, torso_r, st["base"])
    # 3 tones: light on the front edge, dark on the back edge
    e.cap(hip_mid[0] + nx * torso_r * 0.42, hip_mid[1] + ny * torso_r * 0.42,
          chest[0] + nx * torso_r * 0.44, chest[1] + ny * torso_r * 0.44, torso_r * 0.42, st["lt"])
    e.cap(hip_mid[0] - nx * torso_r * 0.55, hip_mid[1] - ny * torso_r * 0.55,
          chest[0] - nx * torso_r * 0.55, chest[1] - ny * torso_r * 0.55, torso_r * 0.44, st["dk"])
    # shoulder yoke keeps the shoulders square under the ink
    e.cap(sh_l[0], sh_l[1], sh_r[0], sh_r[1], torso_r * 0.38, st["base"])

    # ---- belt
    belt_y = hip_y + 0.055 * h
    bx0, by0 = up(-torso_r * 1.02, belt_y)
    bx1, by1 = up(torso_r * 1.02, belt_y)
    e.cap(bx0, by0, bx1, by1, 0.020 * h, st["boot"])
    e.ell(bx1 - (bx1 - bx0) * 0.30, by1 - (by1 - by0) * 0.30, 0.016 * h, 0.016 * h, st["trim"])

    # ---- near leg (in front of the coat)
    draw_leg(e, hip_r, p["feet"][1], l1, l2, cfg["thigh_r"], cfg["shin_r"],
             st["base"], st["boot"], cfg["ankle"], foot_len, st["hat_lt"])

    # ---- near arm
    draw_arm(e, sh_r, p["hands"][1], cfg["upper"], cfg["fore"], 1.0,
             cfg["arm_r"], st["base"], st["glove"])

    # ---- scarf collar + tails (player accent; grunts get a plain collar)
    neck_pt = up(0.0, neck_base - 0.005 * h)
    if unit == "player":
        e.ell(neck_pt[0], neck_pt[1] + 0.010 * h, torso_r * 0.62, 0.017 * h, st["accent"])
        e.ell(neck_pt[0] + 0.008 * h, neck_pt[1] + 0.024 * h, torso_r * 0.48, 0.010 * h, st["accent_lt"])
        sway = p["scarf"]
        for k, off in ((0, 0.0), (1, 1.6)):
            tx0, ty0 = neck_pt[0] - 0.030 * h, neck_pt[1] + 0.018 * h - off * 0.006 * h
            tx1 = tx0 - 0.085 * h + sway * 0.16
            ty1 = ty0 - 0.030 * h - abs(sway) * 0.06
            e.cap(tx0, ty0, tx1, ty1, 0.019 * h - off * 0.003 * h, st["accent"])
            e.cap(tx1, ty1, tx1 - 0.045 * h, ty1 - 0.055 * h + abs(sway) * 0.10,
                  0.013 * h - off * 0.002 * h, st["accent"])
        e.ell(neck_pt[0] + 0.010 * h, neck_pt[1] + 0.006 * h, 0.019 * h, 0.015 * h, st["accent_lt"])
    else:
        e.ell(neck_pt[0], neck_pt[1] + 0.010 * h, torso_r * 0.70, 0.020 * h, st["dk"])
        if unit == "ijaspy":
            # brass collar tabs are the only warm accent that separates ijaspy from ija (spec 1.5)
            e.cap(neck_pt[0] - torso_r * 0.58, neck_pt[1] + 0.014 * h,
                  neck_pt[0] - torso_r * 0.22, neck_pt[1] + 0.004 * h, 0.012 * h, st["trim"])
            e.cap(neck_pt[0] + torso_r * 0.22, neck_pt[1] + 0.004 * h,
                  neck_pt[0] + torso_r * 0.58, neck_pt[1] + 0.014 * h, 0.012 * h, st["trim"])

    # ---- head
    hcx, hcy = hp(0.0, cfg["head_cy"])
    head_r = cfg["head_r"]
    e.cap(neck_pt[0], neck_pt[1] - 0.008 * h, hcx, hcy - head_r * 0.5, head_r * 0.62, C["skin_dk"])
    e.ell(hcx, hcy, head_r * 1.02, head_r, C["skin"])
    e.ell(hcx - head_r * 0.30, hcy - head_r * 0.24, head_r * 0.72, head_r * 0.70, C["skin_dk"])
    e.ell(hcx + head_r * 0.34, hcy + head_r * 0.10, head_r * 0.56, head_r * 0.60, C["skin"])
    e.ell(hcx - head_r * 0.86, hcy - head_r * 0.10, head_r * 0.26, head_r * 0.30, C["skin_dk"])
    # eye / brow / nose (detail lines 0.9 u)
    e.ell(hcx + head_r * 0.62, hcy + head_r * 0.16, head_r * 0.15, head_r * 0.20, C["ink"], detail=True)
    e.cap(hcx + head_r * 0.34, hcy + head_r * 0.52, hcx + head_r * 0.92, hcy + head_r * 0.50,
          head_r * 0.12, C["ink"], detail=True)
    e.cap(hcx + head_r * 0.98, hcy + head_r * 0.02, hcx + head_r * 1.16, hcy - head_r * 0.22,
          head_r * 0.15, C["ink"], detail=True)
    e.cap(hcx + head_r * 0.60, hcy - head_r * 0.62, hcx + head_r * 1.00, hcy - head_r * 0.62,
          head_r * 0.09, C["ink"], detail=True)

    # ---- hat / helmet
    helmet = st["helmet"]
    if helmet == "fedora":
        brim_y = hcy + head_r * 0.46
        crown_r = head_r * 0.62
        crown_top = cfg["hat_top"] - crown_r
        e.ell(hcx - head_r * 0.16, brim_y, head_r * 1.46, head_r * 0.20, st["hat"])
        e.ell(hcx - head_r * 0.16, brim_y + head_r * 0.08, head_r * 1.30, head_r * 0.12, st["hat_lt"])
        e.cap(hcx, brim_y + head_r * 0.10, hcx - head_r * 0.22, crown_top, crown_r, st["hat"])
        e.cap(hcx - head_r * 0.30, brim_y + head_r * 0.20, hcx - head_r * 0.44, crown_top - head_r * 0.10,
              crown_r * 0.34, st["hat_lt"])
        e.cap(hcx - head_r * 0.86, brim_y + head_r * 0.10, hcx + head_r * 0.66, brim_y + head_r * 0.10,
              head_r * 0.15, st["band"])
    elif helmet == "dome":
        e.ell(hcx, hcy + head_r * 0.50, head_r * 1.16, head_r * 1.12, st["hat"])
        e.ell(hcx, hcy + head_r * 1.04, head_r * 0.90, head_r * 0.34, st["hat_lt"])
        e.cap(hcx - head_r * 1.12, hcy + head_r * 0.44, hcx + head_r * 1.12, hcy + head_r * 0.44,
              head_r * 0.20, st["hat"])
    elif helmet == "steel":
        e.ell(hcx, hcy + head_r * 0.46, head_r * 1.34, head_r * 0.92, st["hat"])
        e.ell(hcx - head_r * 0.12, hcy + head_r * 0.86, head_r * 1.02, head_r * 0.38, st["hat_lt"])
        e.cap(hcx - head_r * 1.44, hcy + head_r * 0.34, hcx + head_r * 1.44, hcy + head_r * 0.34,
              head_r * 0.22, st["hat"])
        e.cap(hcx + head_r * 0.10, hcy + head_r * 1.30, hcx + head_r * 0.10, hcy + head_r * 1.72,
              head_r * 0.16, st["hat_lt"])
    elif helmet == "cap":
        # low flat cap (鸭舌帽) with a shallow crown so the silhouette still reaches the spec height
        e.ell(hcx - head_r * 0.08, hcy + head_r * 0.70, head_r * 1.18, head_r * 0.98, st["hat"])
        e.ell(hcx - head_r * 0.24, hcy + head_r * 0.86, head_r * 0.82, head_r * 0.46, st["hat_lt"])
        e.cap(hcx + head_r * 0.30, hcy + head_r * 0.44, hcx + head_r * 1.42, hcy + head_r * 0.30,
              head_r * 0.20, st["hat"])
        e.cap(hcx - head_r * 0.98, hcy + head_r * 0.34, hcx + head_r * 0.62, hcy + head_r * 0.34,
              head_r * 0.13, st["band"])
    else:  # homburg
        brim_y = hcy + head_r * 0.52
        e.ell(hcx, brim_y, head_r * 1.62, head_r * 0.34, st["hat"])
        e.ell(hcx - head_r * 0.10, brim_y + head_r * 0.10, head_r * 1.30, head_r * 0.18, st["hat_lt"])
        crown_top = cfg["hat_top"] - head_r * 0.82
        e.cap(hcx, brim_y + head_r * 0.18, hcx - head_r * 0.08, crown_top, head_r * 0.82, st["hat"])
        e.cap(hcx - head_r * 0.34, brim_y + head_r * 0.28, hcx - head_r * 0.42, crown_top - head_r * 0.10,
              head_r * 0.26, st["hat_lt"])
        e.cap(hcx - head_r * 0.86, brim_y + head_r * 0.22, hcx + head_r * 0.86, brim_y + head_r * 0.22,
              head_r * 0.22, st["band"])

    # ---- boss apron with butcher stains
    if unit == "boss":
        ap_top = hip_y + 0.20 * h
        ap_bot = hip_y - 0.16 * h
        ax0, ay0 = up(-torso_r * 0.72, ap_top)
        ax1, ay1 = up(torso_r * 0.86, ap_bot)
        cx = (ax0 + ax1) * 0.5
        cy = (ay0 + ay1) * 0.5
        e.poly([(cx - torso_r * 0.82, ay0), (cx + torso_r * 0.70, ay0 - 0.02 * h),
                (cx + torso_r * 0.86, ay1), (cx - torso_r * 0.96, ay1)], st["lt"])
        e.poly([(cx + torso_r * 0.02, cy + 0.070 * h), (cx + torso_r * 0.44, cy + 0.050 * h),
                (cx + torso_r * 0.52, cy + 0.012 * h), (cx + torso_r * 0.30, cy - 0.030 * h),
                (cx + torso_r * -0.06, cy - 0.006 * h)], st["accent"])
        e.poly([(cx - torso_r * 0.62, cy - 0.030 * h), (cx - torso_r * 0.26, cy - 0.044 * h),
                (cx - torso_r * 0.30, cy - 0.090 * h), (cx - torso_r * 0.60, cy - 0.072 * h)],
               C["blood_dk"])
        e.ell(cx + torso_r * 0.06, cy + 0.052 * h, torso_r * 0.13, torso_r * 0.14, C["blood_lt"])
        e.ell(cx - torso_r * 0.44, cy + 0.020 * h, torso_r * 0.13, torso_r * 0.15, C["blood"])
        e.ell(cx + torso_r * 0.30, cy - 0.096 * h, torso_r * 0.10, torso_r * 0.12, C["blood_dk"])
        e.cap(ax0, ay0, ax1, ay0 + (ay1 - ay0) * 0.5, 0.012 * h, st["dk"], detail=True)

    # ---- weapon in hand (frame-owned; the player weapon is a separate attachment)
    if st["bat"]:
        hx, hy = p["hands"][1]
        swing = 1.0 if action == "fire" else 0.0
        tipx = hx + (0.10 * h if swing else 0.055 * h)
        tipy = hy + (0.16 * h if swing else 0.20 * h)
        e.cap(hx, hy, tipx, tipy, 0.030 * h, C["ink"])
        e.cap(hx, hy, tipx, tipy, 0.023 * h, C["wood"])
        e.cap(hx + (tipx - hx) * 0.45, hy + (tipy - hy) * 0.45, tipx, tipy, 0.009 * h, C["wood_lt"])
        e.ell(tipx, tipy, 0.026 * h, 0.026 * h, C["ink"])
        e.ell(tipx, tipy, 0.020 * h, 0.020 * h, C["wood"])
        e.cap(hx - (tipx - hx) * 0.20, hy - (tipy - hy) * 0.20, hx + (tipx - hx) * 0.06,
              hy + (tipy - hy) * 0.06, 0.026 * h, C["ink2"])
    elif st["gun"]:
        hx, hy = p["hands"][1]
        tilt = 0.030 * h if action != "fire" else 0.010 * h
        gx, gy = hx + 0.30 * h, hy + tilt
        e.cap(hx - 0.10 * h, hy - 0.035 * h, hx - 0.02 * h, hy - 0.010 * h, 0.030 * h, C["ink"])
        e.cap(hx - 0.10 * h, hy - 0.035 * h, hx - 0.02 * h, hy - 0.010 * h, 0.023 * h, C["wood"])
        e.cap(hx - 0.02 * h, hy, gx, gy, 0.024 * h, C["ink"])
        e.cap(hx - 0.02 * h, hy, gx, gy, 0.017 * h, st["metal"])
        e.cap(hx - 0.01 * h, hy + 0.012 * h, gx - 0.02 * h, gy + 0.012 * h, 0.006 * h, C["u_lt"])
        e.cap(gx - 0.10 * h, gy - 0.034 * h, gx - 0.09 * h, gy + 0.014 * h, 0.012 * h, C["ink"])
        e.cap(gx - 0.10 * h, gy - 0.034 * h, gx - 0.09 * h, gy + 0.010 * h, 0.008 * h, st["metal"])
        e.cap(gx - 0.02 * h, gy + 0.010 * h, gx - 0.01 * h, gy + 0.030 * h, 0.007 * h, st["metal"])
        e.ell(gx - 0.14 * h, gy - 0.004 * h, 0.010 * h, 0.010 * h, st["trim"])
    elif st.get("knife"):
        # knifer: short blade held point-forward, thrust on the fire clip
        hx, hy = p["hands"][1]
        thrust = 1.0 if action == "fire" else 0.0
        ex = hx + 0.10 * h + 0.10 * h * thrust
        ey = hy + 0.03 * h - 0.02 * h * thrust
        e.cap(hx - 0.045 * h, hy - 0.012 * h, ex, ey, 0.022 * h, C["ink"])
        e.cap(hx - 0.045 * h, hy - 0.012 * h, ex, ey, 0.016 * h, C["wood"])
        e.ell(hx - 0.050 * h, hy - 0.012 * h, 0.014 * h, 0.014 * h, st["trim"])
        e.cap(ex, ey, ex + 0.135 * h, ey + 0.022 * h, 0.020 * h, C["ink"])
        e.cap(ex, ey, ex + 0.135 * h, ey + 0.022 * h, 0.013 * h, st["metal"])
        e.cap(ex + 0.012 * h, ey + 0.010 * h, ex + 0.120 * h, ey + 0.030 * h,
              0.004 * h, C["u_lt"], detail=True)
    elif unit == "player":
        e.poly([(hip_r[0] + 0.010 * h, hip_y - 0.010 * h), (hip_r[0] + 0.050 * h, hip_y - 0.020 * h),
                (hip_r[0] + 0.046 * h, hip_y + 0.030 * h), (hip_r[0] + 0.012 * h, hip_y + 0.026 * h)],
               st["boot"])
        e.poly([(hip_r[0] + 0.028 * h, hip_y + 0.006 * h), (hip_r[0] + 0.040 * h, hip_y + 0.002 * h),
                (hip_r[0] + 0.038 * h, hip_y + 0.014 * h), (hip_r[0] + 0.026 * h, hip_y + 0.016 * h)],
               st["trim"])
    if unit == "boss":
        hx, hy = p["hands"][1]
        raise_amt = 0.02 * h
        if action == "fire":
            raise_amt = (0.06, 0.15, 0.02, 0.01)[min(i, 3)] * h
        elif action == "roar":
            raise_amt = 0.035 * h
        gx = hx + 0.055 * h
        gy = hy - 0.010 * h
        e.cap(hx - 0.030 * h, hy - 0.030 * h, gx, gy, 0.020 * h, C["wood"])
        e.ell(hx - 0.048 * h, hy - 0.046 * h, 0.018 * h, 0.018 * h, C["ink2"])
        # blade: tall rectangle, cutting edge forward, spine at the back
        bx0 = gx - 0.012 * h
        bx1 = gx + 0.105 * h
        by0 = gy + 0.020 * h
        by1 = gy + 0.020 * h + 0.200 * h + raise_amt
        e.poly([(bx0, by0), (bx1, by0 + 0.010 * h), (bx1 - 0.006 * h, by1 - 0.030 * h),
                (bx1 - 0.030 * h, by1), (bx0, by1)], st["metal"])
        e.poly([(bx0 + 0.006 * h, by0 + 0.012 * h), (bx1 - 0.012 * h, by0 + 0.022 * h),
                (bx1 - 0.016 * h, by1 - 0.042 * h), (bx0 + 0.006 * h, by1 - 0.020 * h)], C["u_lt"])
        e.cap(bx0 + 0.010 * h, by0 + 0.014 * h, bx0 + 0.010 * h, by1 - 0.016 * h,
              0.010 * h, C["paper2"], detail=True)
        e.ell(bx0 + 0.024 * h, by0 + 0.040 * h, 0.012 * h, 0.012 * h, st["trim"])
        e.ell(bx0 + 0.026 * h, by1 - 0.048 * h, 0.012 * h, 0.012 * h, st["trim"])

    # ---- structure / detail lines (1.4 u and 0.9 u, never rolled into the outline)
    cp0 = up(0.0, cfg["shoulder"] - 0.03 * h)
    cp1 = up(0.0, hip_y + 0.10 * h)
    e.cap(cp0[0] + 0.010 * h, cp0[1], cp1[0] + 0.010 * h, cp1[1], 0.008 * h, C["ink"], detail=True)
    for sgn, shp in ((-1.0, sh_l), (1.0, sh_r)):
        e.cap(shp[0], shp[1], shp[0] + sgn * torso_r * 0.55, shp[1] - 0.012 * h,
              0.007 * h, C["ink"], detail=True)
    hem_y = hip_y - 0.19 * h
    e.cap(up(-torso_r * 1.10, hem_y)[0], up(0, hem_y)[1], up(torso_r * 1.10, hem_y)[0],
          up(0, hem_y)[1], 0.007 * h, C["ink"], detail=True)
    return e



# ---------------------------------------------------------------- vfx (128 px cells)

VFX_SIZE = 128
VFX_OUTLINE = 1.2


def vfx_star(cx, cy, spikes, r_in, r_out, phase=0.0):
    pts = []
    for k in range(spikes * 2):
        a = phase + math.pi * k / spikes
        r = r_out if k % 2 == 0 else r_in
        pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    return pts


def build_vfx(name):
    """Shapes in design units, y up, centred on (0,0)."""
    e = Emit()
    n = int(name.rsplit("_", 1)[1])
    if name.startswith("vfx_blood_flash"):
        e.ell(0, 0, 5.6, 5.6, C["white"])
        e.add(("poly", tuple(vfx_star(0, 0, 9, 3.2, 7.4, 0.18))), C["white"])
        e.ell(0, 0, 2.4, 2.4, C["paper"])
    elif name.startswith("vfx_blood_splat"):
        blob = [(3.0, 0.0), (2.2, 3.4), (-0.4, 4.6), (-3.6, 3.2), (-4.8, -0.4),
                (-2.6, -3.6), (0.8, -4.2), (3.4, -2.2)]
        core = [(x * 2.6, y * 2.6) for (x, y) in blob]
        e.add(("poly", tuple(core)), C["splat"])
        e.ell(-2.6, 1.6, 3.0, 2.2, C["blood_lt"])
        e.ell(3.6, -2.0, 2.2, 1.8, C["blood_dk"])
        for (dx, dy, r) in ((-9.6, 4.2, 2.2), (10.4, 3.0, 1.7), (7.6, -7.4, 2.0),
                            (-7.2, -7.8, 1.5), (1.2, 9.6, 1.9), (-11.2, -1.4, 1.3)):
            e.ell(dx, dy, r, r, C["splat"])
    elif name.startswith("vfx_blood_pool"):
        e.ell(0, 0, 14.0, 6.6, C["splat"])
        e.ell(-3.4, 1.6, 8.6, 3.2, C["blood"])
        e.ell(-6.0, 2.4, 4.2, 1.4, C["blood_lt"])
        e.ell(5.4, -1.8, 3.4, 1.6, C["blood_dk"])
        e.ell(-8.6, -2.0, 2.4, 1.2, C["blood_dk"])
    elif name.startswith("vfx_muzzle"):
        scale = (1.0, 0.78, 0.52)[min(n, 2)]
        e.add(("poly", tuple(vfx_star(0, 0, 7, 2.6 * scale, 11.0 * scale, 0.0))), C["lamp"])
        e.add(("poly", tuple(vfx_star(0, 0, 5, 1.8 * scale, 7.2 * scale, 0.42))), C["white"])
        e.ell(0, 0, 2.6 * scale, 2.6 * scale, C["white"])
        if n >= 2:
            e.ell(-2.0, 1.0, 2.4, 2.0, C["smoke"])
    elif name.startswith("vfx_spark"):
        scale = (1.0, 0.72, 0.44)[min(n, 2)]
        e.add(("poly", tuple(vfx_star(0, 0, 4, 1.4 * scale, 6.4 * scale, 0.0))), C["white"])
        e.add(("poly", tuple(vfx_star(0, 0, 4, 0.8 * scale, 3.6 * scale, 0.7))), C["white"])
        if n >= 1:
            e.ell(0, 0, 1.6 * scale, 1.6 * scale, C["lamp"])
    else:  # explosion 00..05, everything stays inside a 128 px cell
        t = n / 5.0
        r_out = 3.0 + 7.1 * t
        if t > 0.25:
            for (dx, dy, rr) in ((-1.0, 0.9, 0.34), (0.9, 1.0, 0.30), (0.0, 1.3, 0.24)):
                e.ell(dx * r_out, dy * r_out, r_out * rr * (0.7 + t), r_out * rr * (0.6 + t),
                      C["smoke"])
        e.ell(0, 0.0, r_out, r_out * 0.92, C["lamp"])
        e.add(("poly", tuple(vfx_star(0, 0, 7, r_out * 0.62, r_out * 1.42, 0.22))),
              C["white"] if t < 0.45 else C["lamp"])
        e.ell(0, 0.0, r_out * 0.52, r_out * 0.48, C["white"] if t < 0.3 else C["lamp"])
        if t < 0.2:
            e.ell(0, 0.0, r_out * 0.3, r_out * 0.28, C["white"])
    return e.body, e.detail


VFX_FRAMES = ([("vfx_blood_flash_00", "blood stage 0 / hit flash"),
               ("vfx_blood_splat_00", "blood stage 1 / landing decal"),
               ("vfx_blood_pool_00", "blood stage 2 / death pool")] +
              [("vfx_muzzle_%02d" % i, "muzzle flash %d" % i) for i in range(3)] +
              [("vfx_spark_%02d" % i, "impact spark %d" % i) for i in range(3)] +
              [("vfx_explosion_%02d" % i, "explosion %d" % i) for i in range(6)])


def render_vfx(name):
    w = h = VFX_SIZE
    S = PPU * SS
    cv = Canvas(w * SS, h * SS)
    cx = w * 0.5 * SS
    cy = h * 0.5 * SS
    grow = VFX_OUTLINE * PPU * SS

    def mp(geom):
        if geom[0] == "cap":
            return ("cap", cx + geom[1] * S, cy - geom[2] * S, cx + geom[3] * S, cy - geom[4] * S,
                    geom[5] * S)
        if geom[0] == "ell":
            return ("ell", cx + geom[1] * S, cy - geom[2] * S, geom[3] * S, geom[4] * S, -geom[5])
        return ("poly", tuple((cx + x * S, cy - y * S) for (x, y) in geom[1]))

    body, detail = build_vfx(name)
    for geom, _ in body:
        for expanded in expand(mp(geom), grow):
            cv.fill(expanded, C["ink"])
    for geom, color in body:
        cv.fill(mp(geom), color)
    for geom, color in detail:
        cv.fill(mp(geom), color)
    return downsample(cv, w, h)


def write_vfx(outdir):
    os.makedirs(outdir, exist_ok=True)
    cells = []
    for idx, (name, note) in enumerate(VFX_FRAMES):
        rgba = render_vfx(name)
        write_png(os.path.join(outdir, name + ".png"), VFX_SIZE, VFX_SIZE, rgba)
        cells.append((name, idx, note, rgba))
    # atlas page: spec 4.3 page D is 2048 x 2048 with 128 px cells
    page = 2048
    buf = bytearray(page * page * 4)
    for name, idx, note, rgba in cells:
        gx = (idx % 16) * VFX_SIZE
        gy = (idx // 16) * VFX_SIZE
        for y in range(VFX_SIZE):
            si = y * VFX_SIZE * 4
            di = ((gy + y) * page + gx) * 4
            buf[di:di + VFX_SIZE * 4] = rgba[si:si + VFX_SIZE * 4]
    write_png(os.path.join(outdir, "vfx_atlas_00.png"), page, page, buf)
    with open(os.path.join(outdir, "vfx_atlas_00.json"), "w") as handle:
        handle.write("{\n  \"page\": \"vfx_atlas_00.png\",\n  \"size\": 2048,\n"
                     "  \"cell\": 128,\n  \"padding\": 4,\n  \"frames\": [\n")
        rows = []
        for name, idx, note, _ in cells:
            rows.append("    {\"name\": \"%s\", \"x\": %d, \"y\": %d, \"w\": 128, \"h\": 128, \"note\": \"%s\"}"
                        % (name, (idx % 16) * 128, (idx // 16) * 128, note))
        handle.write(",\n".join(rows))
        handle.write("\n  ]\n}\n")
    return len(cells)


# ---------------------------------------------------------------- weapon attachments (128 x 64)

WEAPON_W = 128
WEAPON_H = 64
WEAPON_GRIP = (5.0, 4.6)     # design units, from the canvas bottom-left corner


def build_weapon(kind):
    """Guns are authored muzzle-right in a 32 x 16 u canvas; the grip sits at WEAPON_GRIP."""
    e = Emit()
    wood = C["wood"]
    wood_lt = C["wood_lt"]
    metal = C["iron"]
    brass = C["brass"]

    if kind == "mauser":
        # broomhandle pistol: long thin receiver, box magazine in front of the trigger
        e.cap(4.6, 3.8, 5.2, 5.0, 1.05, wood)
        e.cap(5.2, 5.2, 12.8, 5.5, 1.20, metal)
        e.cap(12.6, 5.5, 17.0, 5.6, 0.55, metal)
        e.poly([(7.6, 4.9), (9.8, 4.9), (10.0, 2.7), (7.9, 2.7)], metal)
        e.cap(8.4, 6.3, 10.6, 6.4, 0.45, metal)
        e.cap(9.9, 6.3, 10.7, 7.2, 0.38, brass)
        e.cap(5.7, 4.0, 7.4, 4.0, 0.22, C["ink"], detail=True)
        e.cap(16.5, 5.9, 16.5, 6.5, 0.26, metal)
        e.ell(17.0, 5.6, 0.52, 0.52, metal)
        e.cap(7.0, 6.1, 10.2, 6.25, 0.14, wood_lt, detail=True)
    elif kind == "mp18":
        # Thompson: wooden stock, drum magazine under the receiver, foregrip
        e.poly([(3.0, 3.4), (5.4, 3.6), (5.4, 6.1), (3.2, 5.9)], wood)
        e.cap(4.8, 5.4, 16.2, 5.7, 1.30, metal)
        e.cap(16.0, 5.7, 27.2, 5.9, 0.55, metal)
        e.cap(17.4, 5.2, 16.9, 3.8, 0.92, wood)
        e.cap(5.6, 5.0, 5.1, 3.8, 0.98, wood)
        e.ell(12.4, 4.7, 2.40, 2.00, metal)
        e.ell(12.4, 4.7, 1.40, 1.15, brass)
        e.cap(8.8, 6.4, 9.8, 6.4, 0.28, metal)
        e.cap(19.0, 6.3, 24.0, 6.35, 0.16, C["ink"], detail=True)
        e.cap(25.6, 5.9, 25.6, 6.6, 0.24, brass)
        e.ell(27.0, 5.9, 0.50, 0.50, metal)
    elif kind == "arisa":
        # pump shotgun: long barrel over a tube magazine, wooden stock and pump
        e.poly([(3.0, 3.2), (5.3, 3.5), (5.3, 6.1), (3.2, 6.2)], wood)
        e.cap(5.0, 5.3, 11.6, 5.6, 1.15, metal)
        e.cap(11.4, 5.8, 28.2, 5.9, 0.58, metal)
        e.cap(11.8, 4.5, 24.2, 4.6, 0.48, metal)
        e.cap(15.2, 4.1, 18.2, 4.1, 1.20, wood_lt)
        e.cap(7.6, 6.3, 9.6, 6.3, 0.38, metal)
        e.cap(20.0, 6.2, 26.0, 6.3, 0.14, C["ink"], detail=True)
        e.ell(27.6, 5.9, 0.45, 0.45, brass)
    else:  # molotov, 32 x 16 u cell with a vertical bottle centred on x = 16
        e.ell(16.0, 5.3, 3.20, 2.10, C["jade"])
        e.poly([(13.2, 5.6), (14.6, 7.8), (17.4, 7.8), (18.8, 5.6)], C["jade"])
        e.cap(16.0, 7.4, 16.0, 10.2, 1.10, C["jade"])
        e.cap(16.0, 9.9, 16.4, 11.2, 0.70, C["paper2"])
        e.ell(16.4, 11.6, 0.85, 0.95, C["lamp"])
        e.ell(16.4, 11.6, 0.38, 0.46, C["white"])
        e.poly([(13.6, 3.8), (18.4, 3.8), (18.2, 5.6), (13.8, 5.6)], C["paper2"])
        e.ell(14.9, 5.5, 0.95, 0.80, C["paper2"])
        e.cap(14.2, 3.6, 14.2, 6.3, 0.28, C["ink"], detail=True)
        e.cap(17.9, 3.6, 17.9, 6.2, 0.20, C["ink"], detail=True)
    return e.body, e.detail


def render_weapon(kind):
    w, h = WEAPON_W, WEAPON_H
    cv = Canvas(w * SS, h * SS)
    S = PPU * SS
    grow = OUTLINE * PPU * SS
    floor = h * SS

    def mp(geom):
        if geom[0] == "cap":
            return ("cap", geom[1] * S, floor - geom[2] * S, geom[3] * S, floor - geom[4] * S,
                    geom[5] * S)
        if geom[0] == "ell":
            return ("ell", geom[1] * S, floor - geom[2] * S, geom[3] * S, geom[4] * S, -geom[5])
        return ("poly", tuple((x * S, floor - y * S) for (x, y) in geom[1]))

    body, detail = build_weapon(kind)
    for geom, color in body:
        mapped = mp(geom)
        if color == C["ink"]:
            cv.fill(mapped, C["ink"])
            continue
        for expanded in expand(mapped, grow):
            cv.fill(expanded, C["ink"])
    for geom, color in body:
        cv.fill(mp(geom), color)
    for geom, color in detail:
        cv.fill(mp(geom), color)
    return downsample(cv, w, h)


def write_weapons(outdir):
    os.makedirs(outdir, exist_ok=True)
    for kind in ("mauser", "mp18", "arisa", "molotov"):
        rgba = render_weapon(kind)
        write_png(os.path.join(outdir, "weapon_%s.png" % kind), WEAPON_W, WEAPON_H, rgba)
    return 4


# ---------------------------------------------------------------- frame render


def map_geom(geom, cx, feet, S):
    if geom[0] == "cap":
        return ("cap", cx + geom[1] * S, feet - geom[2] * S,
                cx + geom[3] * S, feet - geom[4] * S, geom[5] * S)
    if geom[0] == "ell":
        return ("ell", cx + geom[1] * S, feet - geom[2] * S,
                geom[3] * S, geom[4] * S, -geom[5])
    return ("poly", tuple((cx + x * S, feet - y * S) for (x, y) in geom[1]))


def raster(build, w, h, k=1.0):
    S = PPU * SS * k
    cv = Canvas(w * SS, h * SS)
    cx = w * 0.5 * SS
    ground = (h - PAD) * SS
    grow = OUTLINE * PPU * SS
    # design y = 0 (feet) sits one ink ring above the pivot line, so the ink lands on it
    feet = ground - grow
    body, detail = build()
    for geom, color in body:
        mapped = map_geom(geom, cx, feet, S)
        if color == C["ink"]:
            cv.fill(mapped, C["ink"])
            continue
        for expanded in expand(mapped, grow):
            cv.fill(expanded, C["ink"])
    for geom, color in body:
        cv.fill(map_geom(geom, cx, feet, S), color)
    for geom, color in detail:
        cv.fill(map_geom(geom, cx, feet, S), color)
    return downsample(cv, w, h)


def fit_ground(rgba, w, h):
    """Lying / crouched poses may dip below the pivot line: lift them back onto the floor."""
    ground = h - PAD
    top = None
    bottom = None
    for y in range(h):
        row = y * w * 4
        hit = False
        for x in range(w):
            if rgba[row + x * 4 + 3]:
                hit = True
                break
        if hit:
            if top is None:
                top = y
            bottom = y
    if bottom is None or bottom <= ground:
        return rgba
    shift = bottom - ground
    if top - shift < PAD:
        shift = max(0, top - PAD)
    if shift <= 0:
        return rgba
    out = bytearray(len(rgba))
    start = shift * w * 4
    out[0:len(rgba) - start] = rgba[start:]
    return out


def render_character(unit, action, i, n):
    spec = UNIT[unit]
    w, h = spec["canvas"]
    if unit == "dog":
        return w, h, fit_ground(raster(lambda: build_dog(action, i, n), w, h, spec["k"]), w, h)
    return w, h, fit_ground(raster(lambda: _human_lists(unit, action, i, n), w, h, spec["k"]), w, h)


def _human_lists(unit, action, i, n):
    e = build_human(unit, action, i, n)
    return e.body, e.detail



# ---------------------------------------------------------------- hound

def pose_dog(action, i, n):
    ph = 2.0 * math.pi * i / max(1, n)
    s = math.sin(ph)
    p = dict(bob=0.0, jaw=0.0, lean=0.0, swing=0.0, tail=0.0, wf=0.0, off=(0.0, 0.0),
             surf=0.0, head=0.0)
    if action == "idle":
        p["bob"] = 0.7 * s
        p["tail"] = 2.2 * math.sin(ph * 1.0)
        p["jaw"] = 0.25 + 0.20 * math.sin(ph)
        p["head"] = 0.4 * s
    elif action == "run":
        p["swing"] = 1.0
        p["bob"] = 1.5 * abs(math.sin(ph * 2.0))
        p["lean"] = 3.5
        p["tail"] = 3.0 * math.sin(ph)
        p["jaw"] = 0.9
    elif action == "hurt":
        p["lean"] = -6.0 - 2.0 * i
        p["jaw"] = 1.0
        p["bob"] = -0.6
        p["head"] = -4.0
    elif action == "death":
        fall = (0.30, 0.62, 0.86, 1.0)[min(i, 3)]
        p["wf"] = 4.0 * fall
        p["off"] = (0.0, -2.6 * fall)
        p["jaw"] = 1.0
        p["bob"] = -1.2 * fall
    elif action == "jump":
        p["swing"] = 1.0 if i == 0 else -1.0
        p["jaw"] = 1.0
        p["bob"] = 2.0 if i == 0 else -1.0
        p["tail"] = -4.0
    return p


def build_dog(action, i, n):
    p = pose_dog(action, i, n)
    deg = p["wf"]
    ox, oy = p["off"]
    if deg:
        a = math.radians(deg)
        c = math.cos(a)
        sn = math.sin(a)
        pvy = 11.0

        def tf(x, y):
            dy = y - pvy
            return (x * c - dy * sn + ox, x * sn + dy * c + pvy + oy)
    else:
        tf = lambda x, y: (x + ox, y + oy)
    e = Emit(tf)

    base = C["rot"]
    dk = C["rot_dk"]
    bob = p["bob"]
    swing = p["swing"]
    jaw = p["jaw"]
    by = 15.1 + bob

    # legs first (behind the body)
    for k, (lx, off) in enumerate(((-12.0, 0.0), (-8.0, math.pi), (9.0, math.pi), (5.0, 0.0))):
        q = (2.0 * math.pi * i / max(1, n)) + off
        sw = swing * 4.6 * math.cos(q)
        lift = swing * 2.2 * max(0.0, math.sin(q))
        paw_r = 2.0
        paw = (lx + sw * 0.9, paw_r + lift)
        knee = (lx + sw * 0.4, 7.0 + bob)
        e.cap(lx * 0.98, by - 1.0, knee[0], knee[1], 2.5, C["ink"])
        e.cap(lx * 0.98, by - 1.0, knee[0], knee[1], 1.9, dk)
        e.cap(knee[0], knee[1], paw[0], paw[1], paw_r + 0.5, C["ink"])
        e.cap(knee[0], knee[1], paw[0], paw[1], paw_r, dk)
        e.cap(paw[0] - 0.4, paw[1] - 0.2, paw[0] + 1.6, paw[1] - 0.4, paw_r * 0.62, base)

    # tail
    tx = -17.0
    e.cap(tx, by + 1.0, tx - 4.0, by + 4.5 + p["tail"] * 0.5, 2.2, C["ink"])
    e.cap(tx, by + 1.0, tx - 4.0, by + 4.5 + p["tail"] * 0.5, 1.6, base)
    e.cap(tx - 4.0, by + 4.5 + p["tail"] * 0.5, tx - 6.0, by + 7.0 + p["tail"], 1.5, C["ink"])
    e.cap(tx - 4.0, by + 4.5 + p["tail"] * 0.5, tx - 6.0, by + 7.0 + p["tail"], 1.0, dk)

    # torso
    e.cap(-14.0, by + 0.5, 4.0, by + 1.2, 7.3, C["ink"])
    e.cap(-14.0, by + 0.5, 4.0, by + 1.2, 6.5, base)
    e.cap(-2.0, by + 1.0, 7.0, by + 0.6, 7.4, C["ink"])
    e.cap(-2.0, by + 1.0, 7.0, by + 0.6, 6.6, base)
    e.cap(-14.0, by + 2.4, 2.0, by + 2.8, 2.6, dk)
    # exposed ribs
    for r in range(3):
        rx = -9.0 + r * 3.4
        e.cap(rx, by - 5.0, rx + 1.2, by + 3.5, 0.55, C["paper2"], detail=True)
    e.cap(-6.0, by + 5.6, 2.0, by + 6.2, 0.6, C["ink"], detail=True)

    # neck + head
    hy = by + 3.6 + p["head"] * 0.3
    e.cap(4.0, by + 2.0, 11.0, hy + 1.0, 5.0, C["ink"])
    e.cap(4.0, by + 2.0, 11.0, hy + 1.0, 4.2, base)
    e.ell(13.0, hy + 1.5, 5.6, 4.8, C["ink"])
    e.ell(13.0, hy + 1.5, 4.9, 4.1, base)
    e.ell(11.8, hy + 0.4, 3.6, 3.0, dk)
    # snout + jaw
    e.cap(15.0, hy + 0.6, 21.0, hy - 0.2, 3.0, C["ink"])
    e.cap(15.0, hy + 0.6, 21.0, hy - 0.2, 2.4, base)
    e.ell(21.0, hy - 0.4, 2.0, 1.8, C["ink"])
    if jaw > 0.05:
        jaw_drop = 2.2 * jaw
        e.cap(15.0, hy - 2.0 + jaw_drop, 20.5, hy - 1.5 + jaw_drop, 2.1, C["ink"])
        e.cap(15.0, hy - 2.0 + jaw_drop, 20.5, hy - 1.5 + jaw_drop, 1.6, base)
        e.poly([(17.0, hy - 0.6), (20.6, hy - 0.8), (20.4, hy - 1.6 + jaw_drop), (17.0, hy - 1.9 + jaw_drop)],
               C["blood_dk"])
        for t in range(3):
            tx2 = 17.6 + t * 1.5
            e.cap(tx2, hy - 0.8, tx2 + 0.3, hy - 1.3, 0.42, C["paper"], detail=True)
    # ears
    e.ell(10.0, hy + 4.3, 2.3, 2.5, C["ink"], deg=-14.0)
    e.ell(10.2, hy + 4.1, 1.6, 1.8, dk, deg=-14.0)
    e.ell(15.0, hy + 4.0, 2.0, 2.2, C["ink"], deg=12.0)
    e.ell(15.1, hy + 3.8, 1.4, 1.6, dk, deg=12.0)
    # eye
    e.ell(15.6, hy + 1.6, 1.3, 1.5, C["ink"])
    e.ell(15.7, hy + 1.6, 0.75, 0.9, C["rot_eye"])
    # collar
    e.cap(4.0, by + 3.6, 8.0, by + 5.4, 1.1, C["ink"], detail=True)
    return e.body, e.detail



PLAYER = ([("idle", 8), ("walk", 8), ("run", 8), ("fire", 3), ("reload", 4),
           ("crouch", 2), ("hurt", 2), ("death", 8), ("climb", 4), ("hang", 2), ("dash", 2)]
          + [("fire_d%d" % d, 3) for d in range(8)])
ENEMY = [("idle", 4), ("walk", 6), ("fire", 3), ("hurt", 2), ("death", 5), ("crouch", 2)]
BOSS = [("idle", 6), ("walk", 6), ("fire", 4), ("hurt", 2), ("death", 8), ("roar", 4)]
DOG = [("idle", 4), ("run", 8), ("hurt", 2), ("death", 4), ("jump", 2)]

TABLES = {"player": PLAYER, "puppet": ENEMY, "spy": ENEMY, "ija": ENEMY, "ijaspy": ENEMY,
          "boss": BOSS, "dog": DOG}


def write_unit(unit, outdir):
    made = 0
    w, h = UNIT[unit]["canvas"]
    for action, count in TABLES[unit]:
        for i in range(count):
            fw, fh, rgba = render_character(unit, action, i, count)
            name = "char_%s_%s_%02d.png" % (unit, action, i)
            write_png(os.path.join(outdir, name), fw, fh, rgba)
            made += 1
    return made



def make_sheet(unit, out, cols=8, shrink=2, bg=(20, 26, 30)):
    frames = []
    if unit == "weapons":
        w, h = WEAPON_W, WEAPON_H
        frames = [render_weapon(k) for k in ("mauser", "mp18", "arisa", "molotov")]
    else:
        w, h = UNIT[unit]["canvas"]
        for action, count in TABLES[unit]:
            for i in range(count):
                frames.append(render_character(unit, action, i, count)[2])
    tw, th = w // shrink, h // shrink
    rows = (len(frames) + cols - 1) // cols
    sw, sh = tw * cols, th * rows
    sheet_buf = bytearray(sw * sh * 4)
    for i in range(sw * sh):
        sheet_buf[i * 4] = bg[0]
        sheet_buf[i * 4 + 1] = bg[1]
        sheet_buf[i * 4 + 2] = bg[2]
        sheet_buf[i * 4 + 3] = 255
    for n, rgba in enumerate(frames):
        gx = (n % cols) * tw
        gy = (n // cols) * th
        for y in range(th):
            sy = y * shrink
            for x in range(tw):
                si = (sy * w + x * shrink) * 4
                a = rgba[si + 3]
                if not a:
                    continue
                di = ((gy + y) * sw + gx + x) * 4
                sheet_buf[di] = rgba[si]
                sheet_buf[di + 1] = rgba[si + 1]
                sheet_buf[di + 2] = rgba[si + 2]
    write_png(out, sw, sh, sheet_buf)
    print("sheet", out, "%dx%d" % (sw, sh))


def zoom_crop(rgba, w, h, k, x0, y0, x1, y1):
    cw = (x1 - x0) * k
    ch = (y1 - y0) * k
    out = bytearray(cw * ch * 4)
    for y in range(ch):
        sy = y0 + y // k
        for x in range(cw):
            sx = x0 + x // k
            si = (sy * w + sx) * 4
            di = (y * cw + x) * 4
            out[di:di + 4] = rgba[si:si + 4]
    return out


def main(argv):
    os.makedirs(CHAR_DIR, exist_ok=True)
    target = argv[1] if len(argv) > 1 else "all"
    if target == "debug":
        unit, action, index = argv[2], argv[3], int(argv[4])
        count = dict(TABLES[unit])[action]
        w, h, rgba = render_character(unit, action, index, count)
        out = argv[5] if len(argv) > 5 else "/tmp/frame.png"
        if len(argv) > 6 and argv[6] == "zoom":
            k = 2
            if h == 192:
                box = zoom_crop(rgba, w, h, k, 40, 20, 280, 180)
                write_png(out, 240 * k, 160 * k, box)
            elif h == 448:
                box = zoom_crop(rgba, w, h, k, 40, 10, 408, 440)
                write_png(out, 368 * k, 430 * k, box)
            else:
                box = zoom_crop(rgba, w, h, k, 60, 10, 260, 310)
                write_png(out, 200 * k, 300 * k, box)
        else:
            write_png(out, w, h, rgba)
        print("wrote", out)
        return 0

    if target == "vfx":
        n = write_vfx(VFX_DIR)
        print("vfx      %3d frames -> %s" % (n, VFX_DIR))
        return 0

    if target == "weapon":
        n = write_weapons(WEAPON_DIR)
        print("weapon   %3d files  -> %s" % (n, WEAPON_DIR))
        return 0

    if target == "sheet":
        make_sheet(argv[2], argv[3])
        return 0

    total = 0
    units = ["player", "boss", "puppet", "spy", "ija", "ijaspy", "dog"] if target == "all" else [target]
    for unit in units:
        if unit == "vfx":
            continue
        n = write_unit(unit, CHAR_DIR)
        total += n
        print("%-8s %3d frames" % (unit, n))
    print("wrote %d character frames -> %s" % (total, CHAR_DIR))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
