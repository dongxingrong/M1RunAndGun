#!/usr/bin/env python3
"""Generate M1 placeholder sprite frames (PH_*.png) from the GGC-Art v1.0 spec.

No PIL / numpy in the build environment, so this file carries its own tiny rasteriser
(capsules + discs, hard edges, 1 px ink outline) and a minimal PNG writer.

Contract (spec section 3.1 and 7):
  * player / enemies : 320 x 320 canvas, 32 px padding, feet 32 px above the bottom
  * boss             : 448 x 448 canvas, 384 px body, pivot (0.5, 0.071)
  * dog              : 320 x 192 canvas, 192 x 104 px body, pivot (0.5, 0.167)
  * weapons          : 128 x 64 canvas
Placeholder rule (spec 7.3): flat faction colour silhouette + 1 px ink edge, no detail.

Usage: python3 Tools/gen_placeholder_art.py
"""

import os
import struct
import zlib
from math import sin, cos, radians, pi

INK = (0x14, 0x10, 0x0E)
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..",
                    "Assets", "Resources", "Art", "PH")

# ---------------------------------------------------------------- rasteriser


class Canvas(object):
    def __init__(self, w, h):
        self.w = w
        self.h = h
        self.buf = bytearray(w * h * 4)

    def _set(self, x, y, color):
        i = (y * self.w + x) * 4
        self.buf[i:i + 4] = bytes((color[0], color[1], color[2], 255))

    def fill(self, shape, color, grow=0.0):
        if shape[0] == "disc":
            cx, cy, r = shape[1], shape[2], shape[3] + grow
            self.disc(cx, cy, r, color)
        else:
            self.capsule(shape[1], shape[2], shape[3], shape[4], shape[5] + grow, color)

    def disc(self, cx, cy, r, color):
        r2 = r * r
        x0 = max(0, int(cx - r) - 1)
        x1 = min(self.w - 1, int(cx + r) + 1)
        y0 = max(0, int(cy - r) - 1)
        y1 = min(self.h - 1, int(cy + r) + 1)
        for y in range(y0, y1 + 1):
            dy = y + 0.5 - cy
            dy2 = dy * dy
            for x in range(x0, x1 + 1):
                dx = x + 0.5 - cx
                if dx * dx + dy2 <= r2:
                    self._set(x, y, color)

    def capsule(self, ax, ay, bx, by, r, color):
        r2 = r * r
        x0 = max(0, int(min(ax, bx) - r) - 1)
        x1 = min(self.w - 1, int(max(ax, bx) + r) + 1)
        y0 = max(0, int(min(ay, by) - r) - 1)
        y1 = min(self.h - 1, int(max(ay, by) + r) + 1)
        vx = bx - ax
        vy = by - ay
        vv = vx * vx + vy * vy
        if vv < 1e-6:
            self.disc(ax, ay, r, color)
            return
        for y in range(y0, y1 + 1):
            py = y + 0.5
            for x in range(x0, x1 + 1):
                px = x + 0.5
                t = ((px - ax) * vx + (py - ay) * vy) / vv
                if t < 0.0:
                    t = 0.0
                elif t > 1.0:
                    t = 1.0
                dx = px - (ax + vx * t)
                dy = py - (ay + vy * t)
                if dx * dx + dy * dy <= r2:
                    self._set(x, y, color)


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
    png = (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) +
           chunk(b"IDAT", comp) + chunk(b"IEND", b""))
    with open(path, "wb") as handle:
        handle.write(png)


# ---------------------------------------------------------------- figures

BASE = {
    "player": (0x35, 0x52, 0x5F),
    "puppet": (0x5F, 0x6A, 0x73),
    "spy": (0x4A, 0x57, 0x48),
    "ija": (0x8A, 0x7A, 0x4E),
    "ijaspy": (0x3E, 0x4A, 0x36),
    "boss": (0xE4, 0xD5, 0xB4),
    "dog": (0x8A, 0x9B, 0x6A),
}

HEIGHT = {
    "player": 256,
    "puppet": 224,
    "spy": 224,
    "ija": 232,
    "ijaspy": 232,
    "boss": 384,
}


def rot(x, y, a):
    c, s = cos(a), sin(a)
    return x * c + y * s, -x * s + y * c


def human_shapes(variant, action, index, count):
    """Build a stick-then-capsule silhouette in local space, y up, feet at y = 0."""
    h = HEIGHT[variant]
    u = float(h)

    swing = 0.0
    arm = 0.0
    lean = 0.0
    bob = 0.0
    crouch = 0.0
    fall = 0.0
    arms_up = 0.0
    gun = False
    coat = variant in ("player", "boss")

    phase = 2.0 * pi * index / max(1, count)
    if action == "idle":
        bob = sin(phase) * 0.008 * u
        arm = sin(phase) * 0.010 * u
    elif action == "walk":
        swing = sin(phase) * 0.115 * u
        arm = -sin(phase) * 0.070 * u
        bob = abs(sin(phase)) * 0.016 * u
        lean = 3.0
    elif action == "run":
        swing = sin(phase) * 0.150 * u
        arm = -sin(phase) * 0.090 * u
        bob = abs(sin(phase)) * 0.022 * u
        lean = 8.0
    elif action == "fire":
        gun = True
        arm = 0.0
        lean = 4.0
        if index == 0:
            lean = 1.0
        elif index == 1:
            lean = 7.0
    elif action == "reload":
        lean = 9.0
        arm = -0.05 * u
    elif action == "crouch":
        crouch = 1.0 if index == 1 else 0.85
        gun = True
        lean = 6.0
    elif action == "hurt":
        lean = -12.0
        arm = 0.06 * u
        bob = -0.01 * u
    elif action == "death":
        fall = (index + 1.0) / count
        lean = -14.0 * fall
        arm = 0.10 * u
    elif action == "climb":
        arms_up = 1.0
        swing = sin(phase) * 0.05 * u
        lean = 2.0
    elif action == "hang":
        arms_up = 1.0
        swing = sin(phase) * 0.03 * u
    elif action == "dash":
        lean = 26.0
        swing = -0.10 * u
        arm = -0.06 * u
    elif action == "roar":
        lean = -10.0
        arm = 0.11 * u
        bob = 0.01 * u

    shapes = []

    hip_y = 0.355 * u
    head_y = 0.855 * u
    head_r = 0.092 * u
    shoulder_y = 0.700 * u
    torso_r = 0.112 * u
    arm_r = 0.033 * u
    leg_r = 0.046 * u

    # lowest point of the leg capsule sits exactly on the pivot line
    foot_y = leg_r

    # legs
    shapes.append(("cap", -0.030 * u, hip_y, -0.085 * u - swing, foot_y, leg_r))
    shapes.append(("cap", 0.030 * u, hip_y, 0.085 * u + swing, foot_y, leg_r))

    # coat / skirt behind the torso
    if coat:
        flare = 0.16 * u + abs(swing) * 0.25
        shapes.append(("cap", 0.0, 0.60 * u, -0.035 * u, 0.30 * u, flare))

    # torso
    shapes.append(("cap", 0.0, hip_y + 0.02 * u, 0.0, shoulder_y, torso_r))

    # arms
    if arms_up > 0.0:
        shapes.append(("cap", -0.10 * u, shoulder_y, -0.11 * u, shoulder_y + 0.20 * u + swing, arm_r))
        shapes.append(("cap", 0.10 * u, shoulder_y, 0.11 * u, shoulder_y + 0.20 * u - swing, arm_r))
    else:
        shapes.append(("cap", -0.10 * u, shoulder_y, -0.13 * u - arm, 0.44 * u, arm_r))
        shapes.append(("cap", 0.10 * u, shoulder_y, 0.14 * u + arm, 0.45 * u, arm_r))
        if gun:
            shapes.append(("cap", 0.14 * u + arm, 0.46 * u, 0.14 * u + arm + 0.19 * u, 0.50 * u, 0.024 * u))

    # neck + head
    shapes.append(("disc", 0.0, head_y, head_r))

    # head gear keeps the silhouettes apart at 25 % scale
    if variant in ("puppet", "spy"):
        shapes.append(("cap", -0.075 * u, head_y + 0.062 * u, 0.075 * u, head_y + 0.062 * u, 0.016 * u))
        shapes.append(("disc", 0.0, head_y + 0.060 * u, 0.078 * u))
    elif variant in ("ija", "ijaspy"):
        shapes.append(("cap", -0.135 * u, head_y + 0.048 * u, 0.135 * u, head_y + 0.048 * u, 0.020 * u))
        shapes.append(("disc", 0.0, head_y + 0.056 * u, 0.104 * u))
    elif variant == "boss":
        shapes.append(("cap", -0.14 * u, head_y + 0.070 * u, 0.14 * u, head_y + 0.070 * u, 0.022 * u))
        shapes.append(("cap", 0.0, head_y + 0.075 * u, 0.0, head_y + 0.140 * u, 0.075 * u))
    else:
        shapes.append(("cap", -0.10 * u, head_y + 0.072 * u, 0.10 * u, head_y + 0.072 * u, 0.018 * u))
        shapes.append(("cap", 0.0, head_y + 0.075 * u, 0.0, head_y + 0.120 * u, 0.070 * u))

    # global pose: crouch squash, lean, fall over, bob
    a = radians(lean)
    sy = 1.0 - 0.34 * crouch
    out = []
    pivot_y = 0.10 * u
    fa = radians(-84.0 * fall)
    for shape in shapes:
        pts = []
        if shape[0] == "cap":
            for (x, y) in ((shape[1], shape[2]), (shape[3], shape[4])):
                rx, ry = rot(x, y - pivot_y, fa)
                ry += pivot_y
                rx += 0.50 * u * fall
                rx2, ry2 = rot(rx, ry * sy + bob, a)
                pts.append((rx2, ry2))
            out.append(("cap", pts[0][0], pts[0][1], pts[1][0], pts[1][1], shape[5]))
        else:
            rx, ry = rot(shape[1], shape[2] - pivot_y, fa)
            ry += pivot_y
            rx += 0.50 * u * fall
            rx2, ry2 = rot(rx, ry * sy + bob, a)
            out.append(("disc", rx2, ry2, shape[3]))
    return out, u


def draw_human(canvas, variant, action, index, count):
    shapes, u = human_shapes(variant, action, index, count)
    cx = canvas.w * 0.5
    feet = canvas.h - 32.0
    mapped = []
    for shape in shapes:
        if shape[0] == "cap":
            mapped.append(("cap", cx + shape[1], feet - shape[2], cx + shape[3], feet - shape[4], shape[5]))
        else:
            mapped.append(("disc", cx + shape[1], feet - shape[2], shape[3]))
    base = BASE[variant]
    for shape in mapped:
        canvas.fill(shape, INK, 1.0)
    for shape in mapped:
        canvas.fill(shape, base, 0.0)


def draw_dog(canvas, action, index, count):
    """320 x 192 canvas, 192 x 104 px body, 32 px bottom padding."""
    cx = canvas.w * 0.5
    feet = canvas.h - 32.0
    phase = 2.0 * pi * index / max(1, count)
    swing = 0.0
    lean = 0.0
    fall = 0.0
    bob = 0.0
    jaw = 0.0

    if action == "run":
        swing = sin(phase) * 16.0
        bob = abs(sin(phase)) * 3.0
        lean = 4.0
    elif action == "idle":
        bob = sin(phase) * 2.0
    elif action == "hurt":
        lean = -8.0
        jaw = 1.0
    elif action == "death":
        fall = (index + 1.0) / count
        jaw = 1.0
    elif action == "jump":
        swing = 12.0 if index == 1 else -12.0

    body_y = feet - 46.0 - bob
    shapes = []
    # torso
    shapes.append(("cap", cx - 66.0, body_y, cx + 34.0, body_y - 6.0, 30.0))
    # head, snout, ears
    shapes.append(("disc", cx + 74.0, body_y - 22.0, 25.0))
    shapes.append(("cap", cx + 76.0, body_y - 18.0, cx + 108.0, body_y - 14.0, 12.0))
    shapes.append(("disc", cx + 64.0, body_y - 38.0, 9.0))
    shapes.append(("disc", cx + 86.0, body_y - 36.0, 8.0))
    if jaw > 0.0:
        shapes.append(("cap", cx + 82.0, body_y - 8.0, cx + 104.0, body_y + 2.0, 9.0))
    # tail
    shapes.append(("cap", cx - 92.0, body_y - 4.0, cx - 124.0, body_y - 34.0, 7.0))
    # legs
    for sx, off in ((-56.0, swing), (-42.0, -swing * 0.7), (44.0, -swing * 0.8), (58.0, swing * 0.9)):
        shapes.append(("cap", cx + sx, body_y + 6.0, cx + sx + off * 0.6, feet - 9.0, 9.0))

    a = radians(lean)
    pivot_y = body_y + 40.0
    fa = radians(88.0 * fall)
    mapped = []
    for shape in shapes:
        if shape[0] == "cap":
            pts = []
            for (x, y) in ((shape[1], shape[2]), (shape[3], shape[4])):
                rx, ry = rot(x - cx, y - pivot_y, fa + a)
                pts.append((cx + rx, pivot_y + ry))
            mapped.append(("cap", pts[0][0], pts[0][1], pts[1][0], pts[1][1], shape[5]))
        else:
            rx, ry = rot(shape[1] - cx, shape[2] - pivot_y, fa + a)
            mapped.append(("disc", cx + rx, pivot_y + ry, shape[3]))

    base = BASE["dog"]
    for shape in mapped:
        canvas.fill(shape, INK, 1.0)
    for shape in mapped:
        canvas.fill(shape, base, 0.0)


def draw_weapon(canvas, kind):
    # 128 x 64, barrel pointing right, grip at hand_r
    shapes = []
    if kind == "knife":
        shapes.append(("cap", 24.0, 30.0, 96.0, 26.0, 5.0))
        shapes.append(("cap", 16.0, 32.0, 32.0, 31.0, 7.0))
    elif kind == "molotov":
        shapes.append(("cap", 64.0, 20.0, 64.0, 42.0, 10.0))
        shapes.append(("cap", 64.0, 42.0, 64.0, 52.0, 5.0))
    else:
        length = {"mauser": 62.0, "mp18": 78.0, "arisa": 92.0}[kind]
        shapes.append(("cap", 18.0, 30.0, 18.0 + length, 30.0, 6.0))
        shapes.append(("cap", 24.0, 34.0, 20.0, 52.0, 6.0))
        shapes.append(("cap", 30.0, 32.0, 46.0, 36.0, 4.0))
    for shape in shapes:
        canvas.fill(shape, INK, 1.0)
    for shape in shapes:
        canvas.fill(shape, (0x3E, 0x45, 0x4E), 0.0)


# ---------------------------------------------------------------- frame tables

PLAYER = [("idle", 8), ("walk", 8), ("run", 8), ("fire", 3), ("reload", 4), ("crouch", 2),
          ("hurt", 2), ("death", 8), ("climb", 4), ("hang", 2), ("dash", 2)]
ENEMY = [("idle", 4), ("walk", 6), ("fire", 3), ("hurt", 2), ("death", 5), ("crouch", 2)]
BOSS = [("idle", 6), ("walk", 6), ("fire", 4), ("hurt", 2), ("death", 8), ("roar", 4)]
DOG = [("idle", 4), ("run", 8), ("hurt", 2), ("death", 4), ("jump", 2)]

CANVAS = {
    "player": (320, 320),
    "puppet": (320, 320),
    "spy": (320, 320),
    "ija": (320, 320),
    "ijaspy": (320, 320),
    "boss": (448, 448),
    "dog": (320, 192),
}


def main():
    if not os.path.isdir(ROOT):
        os.makedirs(ROOT)

    made = 0
    tables = {
        "player": PLAYER,
        "puppet": ENEMY,
        "spy": ENEMY,
        "ija": ENEMY,
        "ijaspy": ENEMY,
        "boss": BOSS,
    }

    for variant, table in tables.items():
        w, h = CANVAS[variant]
        for action, count in table:
            for i in range(count):
                canvas = Canvas(w, h)
                draw_human(canvas, variant, action, i, count)
                name = "PH_char_%s_%s_%02d.png" % (variant, action, i)
                write_png(os.path.join(ROOT, name), canvas)
                made += 1

    w, h = CANVAS["dog"]
    for action, count in DOG:
        for i in range(count):
            canvas = Canvas(w, h)
            draw_dog(canvas, action, i, count)
            write_png(os.path.join(ROOT, "PH_char_dog_%s_%02d.png" % (action, i)), canvas)
            made += 1

    for kind in ("mauser", "mp18", "arisa", "knife", "molotov"):
        canvas = Canvas(128, 64)
        draw_weapon(canvas, kind)
        write_png(os.path.join(ROOT, "PH_weapon_%s.png" % kind), canvas)
        made += 1

    print("wrote %d placeholder frames to %s" % (made, os.path.normpath(ROOT)))


if __name__ == "__main__":
    main()
