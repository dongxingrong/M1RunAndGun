#!/usr/bin/env python3
"""Generate the M11 month-card day-scene cutscenes (GGC-Art v1.0 section 1 + P2-4).

Three 640 x 360 full-bleed illustrations, one art language: flat palette-exact ink plates,
hard binary alpha, 2.4 u contour, halftone only in the sky, and a composed calm third on the
left because the HUD lays a paper text panel there (text never covers the subject).

  story_stage1_card   第一关任务卡：巷口晨光，主角背影走向弄堂
  story_stage2_card   第二关任务卡：码头仓库、吊机与木箱
  story_ending        终局 / 结局：日出江面，双人背影走向光里

No PIL / numpy: the shared rasteriser and PNG writer from Tools/gen_ui_art.py are reused, so
the palette, contour and halftone rules stay identical to the M9 skin.

Usage: python3 Tools/gen_m11_story_art.py
Output: Assets/Resources/Art/Story/
"""

import os
import sys
from math import cos, sin, pi

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from gen_ui_art import Canvas, write_png, draw_text, text_center, C, INK, PAPER, PAPER2

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
OUT_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Story")

# GGC-Art section 1 faction colours, identical to ArtSpec.cs (gen_ui_art only carries the base set).
PLAYER = (0x35, 0x52, 0x5F)
PLAYER_LT = (0x4E, 0x74, 0x88)
PLAYER_DK = (0x24, 0x38, 0x44)
SKIN = (0xEB, 0xB9, 0x8D)
SKIN_DK = (0xC9, 0x8D, 0x66)
BLOOD = (0xB0, 0x1B, 0x1B)
BLOOD_LT = (0xE2, 0x3B, 0x2E)
IRON = (0x3E, 0x45, 0x4E)
INK2 = (0x2A, 0x21, 0x1C)
WOOD = (0x8A, 0x5A, 0x32)
WOOD_LT = (0xB4, 0x7C, 0x48)
BRICK = (0x7A, 0x3B, 0x32)
BRICK_LT = (0x9A, 0x54, 0x48)
BRICK_DK = (0x4E, 0x24, 0x1F)
PLASTER = (0xA8, 0x80, 0x4F)
JADE = (0x2E, 0x8C, 0x74)
LANTERN = (0xD8, 0x38, 0x2B)
BRASS = (0xD9, 0xA4, 0x41)
GOLD = (0xE8, 0xB4, 0x4A)
LAMP = (0xF6, 0xC8, 0x77)
WINDOW = (0xFF, 0xE3, 0xA8)
WHITE = (0xFF, 0xF6, 0xDC)
MOON = (0xFB, 0xF0, 0xCE)
SKY0 = (0x08, 0x23, 0x2A)
SKY1 = (0x12, 0x42, 0x4A)
SKY2 = (0x25, 0x6A, 0x67)
FAR = (0x2C, 0x65, 0x68)
SMOKE = (0x8C, 0x7E, 0x6C)
CRIMSON = (0xC8, 0x32, 0x2B)
BOSS = (0xE4, 0xD5, 0xB4)
BOSS_LT = (0xF3, 0xE5, 0xCB)


def figure(c, x, ground, height, coat=PLAYER, lt=PLAYER_LT, dk=PLAYER_DK,
           scarf=CRIMSON, stride=1, hat=True, gun=True, tail=-1):
    """Back-view runner, 64 u tall at height=64, inked with the same 2.4 u contour as sprites."""
    s = height / 64.0
    t = max(2, int(round(2.4)))

    shapes = []

    def rect(x0, y0, x1, y1, color):
        shapes.append(("r", x0, y0, x1, y1, color))

    def disc(cx, cy, r, color):
        shapes.append(("d", cx, cy, r, color))

    def tri(p0, p1, p2, color):
        shapes.append(("t", p0, p1, p2, color))

    def line(x0, y0, x1, y1, th, color):
        shapes.append(("l", x0, y0, x1, y1, th, color))

    hip = ground - 22 * s
    shoulder = ground - 52 * s
    head_y = ground - 57 * s

    # legs: heel first, stride in design units
    leg_w = 7 * s
    line(x - 4 * s, hip, x - 4 * s - stride * 4 * s, ground - 1 * s, leg_w, dk)
    line(x + 4 * s, hip, x + 4 * s + stride * 4 * s, ground - 1 * s, leg_w, coat)
    rect(x - 5 * s, ground - 4 * s, x - 1 * s + stride * 4 * s, ground, INK)

    # coat: flared back, one lit edge, one shadow edge
    rect(x - 13 * s, shoulder, x + 13 * s, hip + 2 * s, coat)
    tri((x - 13 * s, hip + 2 * s), (x - 17 * s, hip + 10 * s), (x + 3 * s, hip + 10 * s), coat)
    rect(x - 13 * s, shoulder, x - 9 * s, hip + 2 * s, lt)
    rect(x + 9 * s, shoulder, x + 13 * s, hip + 2 * s, dk)

    # shoulders and neck
    rect(x - 11 * s, shoulder - 4 * s, x + 11 * s, shoulder + 3 * s, coat)

    # head + hat
    disc(x, head_y, 7.5 * s, SKIN)
    if hat:
        rect(x - 12 * s, head_y - 9 * s, x + 12 * s, head_y - 4 * s, INK)
        rect(x - 7 * s, head_y - 16 * s, x + 7 * s, head_y - 9 * s, INK2)
        rect(x - 9 * s, head_y - 6 * s, x + 9 * s, head_y - 4 * s, INK)

    # crimson scarf: the only saturated silhouette in the frame, one tail only
    rect(x - 10 * s, shoulder - 7 * s, x + 10 * s, shoulder, scarf)
    tri((x + tail * 8 * s, shoulder - 4 * s), (x + tail * 26 * s, shoulder - 11 * s),
        (x + tail * 8 * s, shoulder + 3 * s), scarf)
    rect(x + tail * 8 * s, shoulder - 6 * s, x + tail * 20 * s, shoulder - 2 * s, scarf)

    # arm + slung gun
    if gun:
        line(x + 9 * s, shoulder + 2 * s, x + 15 * s, hip - 2 * s, 6 * s, coat)
        line(x - 4 * s, hip - 8 * s, x + 18 * s, hip - 20 * s, 3 * s, IRON)
        line(x + 4 * s, hip - 12 * s, x + 15 * s, hip - 18 * s, 3 * s, WOOD)

    # ink pass
    for sh in shapes:
        kind = sh[0]
        if kind == "r":
            c.rect(sh[1] - t, sh[2] - t, sh[3] + t, sh[4] + t, INK)
        elif kind == "d":
            c.disc(sh[1], sh[2], sh[3] + t, INK)
        elif kind == "t":
            p0, p1, p2 = sh[1], sh[2], sh[3]
            for ox, oy in ((-t, 0), (t, 0), (0, -t), (0, t)):
                c.tri((p0[0] + ox, p0[1] + oy), (p1[0] + ox, p1[1] + oy),
                      (p2[0] + ox, p2[1] + oy), INK)
        elif kind == "l":
            c.line(sh[1], sh[2], sh[3], sh[4], int(sh[5]) + t, INK)

    # colour pass
    for sh in shapes:
        kind = sh[0]
        if kind == "r":
            c.rect(sh[1], sh[2], sh[3], sh[4], sh[5])
        elif kind == "d":
            c.disc(sh[1], sh[2], sh[3], sh[4])
        elif kind == "t":
            c.tri(sh[1], sh[2], sh[3], sh[4])
        elif kind == "l":
            c.line(sh[1], sh[2], sh[3], sh[4], int(sh[5]), sh[6])


def halftone(c, x0, x1, y0, y1, color=LAMP, step=16, size=3):
    for gy in range(y0, y1, step):
        for gx in range(x0 + (gy // step % 2) * step // 2, x1, step):
            c.rect(gx, gy, gx + size, gy + size, color)


def frame(c, accent=CRIMSON):
    """Month-card frame: 2.4 u ink border, brass hairline, corner brackets, 1937 stamp."""
    c.frame(0, 0, 640, 360, 4, INK)
    c.frame(7, 7, 633, 353, 1, BRASS)
    for (x, y, dx, dy) in ((4, 4, 34, 1), (4, 4, 1, 34),
                           (636, 4, -34, 1), (636, 4, -1, 34),
                           (4, 356, 34, -1), (4, 356, 1, -34),
                           (636, 356, -34, -1), (636, 356, -1, -34)):
        c.rect(min(x, x + dx), min(y, y + dy), max(x, x + dx) + 1, max(y, y + dy) + 1, INK)
    c.rect(548, 14, 626, 40, INK)
    c.rect(551, 17, 623, 37, PAPER)
    text_center(c, 587, 20, "1937", 2, INK)
    c.rect(548, 41, 626, 44, accent)


def sky(c, horizon=200):
    c.rect(0, 0, 640, 92, WINDOW)
    c.rect(0, 92, 640, 150, LAMP)
    c.rect(0, 150, 640, horizon, PAPER)
    c.rect(0, horizon, 640, 360, PAPER2)


def sun(c, cx, cy, r):
    c.disc(cx, cy, r + 5, BRASS)
    c.disc(cx, cy, r, WHITE)
    c.disc(cx, cy, r - 8, MOON)
    for i in range(12):
        a = i * pi / 6 + 0.12
        c.line(cx + cos(a) * (r + 10), cy + sin(a) * (r + 10),
               cx + cos(a) * (r + 22), cy + sin(a) * (r + 22), 3, BRASS)


def street(c, y=318):
    c.rect(0, y, 640, 360, PAPER2)
    c.rect(0, y, 640, y + 3, INK)
    for i in range(9):
        c.rect(10 + i * 74, y + 12, 58 + i * 74, y + 16, PAPER)
    for i in range(4):
        c.rect(0, y + 26 + i * 5, 640, y + 27 + i * 5, PAPER)


def alley_blocks(c):
    # left brick block (under the text panel)
    c.rect(0, 118, 236, 330, BRICK)
    c.rect(0, 118, 236, 130, BRICK_LT)
    c.rect(0, 130, 236, 136, BRICK_DK)
    for wy in (154, 214, 274):
        c.rect(18, wy, 96, wy + 46, BRICK_DK)
        c.rect(23, wy + 5, 91, wy + 41, WINDOW)
        c.rect(55, wy + 5, 59, wy + 41, BRICK_DK)
        c.rect(23, wy + 22, 91, wy + 25, BRICK_DK)
    c.rect(132, 150, 196, 296, JADE)
    c.frame(132, 150, 196, 296, 3, INK)
    text_center(c, 164, 164, "NO.76", 2, PAPER)
    for i in range(3):
        c.rect(140, 196 + i * 28, 188, 202 + i * 28, PAPER)
    c.rect(0, 318, 236, 330, BRICK_DK)

    # right plaster block, kept lighter so the runner reads against it
    c.rect(486, 104, 640, 330, PLASTER)
    c.rect(486, 104, 640, 116, BRICK_LT)
    for i in range(6):
        x = 496 + i * 24
        c.rect(x, 124, x + 3, 316, BRICK)
    for wy in range(136, 300, 40):
        c.rect(500, wy, 526, wy + 26, BRICK_DK)
        c.rect(504, wy + 4, 522, wy + 22, WINDOW)
        c.rect(544, wy, 570, wy + 26, BRICK_DK)
        c.rect(548, wy + 4, 566, wy + 22, LAMP)
        c.rect(584, wy, 610, wy + 26, BRICK_DK)
        c.rect(588, wy + 4, 606, wy + 22, WINDOW)
    c.rect(486, 318, 640, 330, BRICK_DK)

    # shikumen gate: stone lintel, corbels and a straight lane beyond
    c.rect(236, 120, 486, 206, BRICK_LT)
    c.rect(236, 120, 486, 126, BRICK_DK)
    c.rect(248, 134, 474, 152, PLASTER)
    c.rect(248, 134, 474, 138, PAPER2)
    c.rect(248, 152, 474, 158, BRICK_DK)
    c.rect(242, 152, 258, 206, PLASTER)
    c.rect(464, 152, 480, 206, PLASTER)
    c.rect(236, 206, 256, 330, BRICK)
    c.rect(466, 206, 486, 330, BRICK)
    c.rect(256, 158, 466, 318, SKY2)
    c.rect(256, 158, 466, 164, SKY1)
    c.rect(250, 318, 472, 322, INK)
    for i in range(4):
        c.rect(260, 176 + i * 32, 462, 179 + i * 32, PAPER2)


def lantern(c, x, y, r=13):
    c.rect(x - 1, y - r - 16, x + 1, y - r, INK)
    c.rect(x - 13, y - r - 3, x + 13, y - r + 2, BRASS)
    c.disc(x, y, r, LANTERN)
    c.rect(x - 13, y + r - 2, x + 13, y + r + 3, BRASS)
    c.rect(x - 4, y + r + 3, x + 4, y + r + 9, GOLD)
    c.rect(x - 3, y - r, x + 3, y + r, BLOOD_LT)


def stage1():
    c = Canvas(640, 360)
    sky(c, 318)
    sun(c, 512, 62, 30)
    halftone(c, 300, 640, 16, 104)
    # distant skyline
    for x0, top, w in ((238, 168, 34), (276, 158, 28), (308, 174, 40),
                       (352, 154, 30), (386, 170, 34), (424, 160, 30)):
        c.rect(x0, top, x0 + w, 200, SMOKE)
        for wx in range(x0 + 4, x0 + w - 4, 9):
            if (wx + top) % 27 < 9:
                c.rect(wx, top + 8, wx + 3, top + 14, LAMP)

    alley_blocks(c)
    street(c, 318)

    # foreground runner, back view, walking into the alley
    figure(c, 470, 330, 150, stride=1)
    # a second, smaller silhouette deeper in the lane
    figure(c, 372, 312, 86, coat=PLAYER_DK, lt=PLAYER, dk=PLAYER_DK,
           scarf=CRIMSON, stride=-1, gun=False)
    # long morning shadow
    c.tri((448, 330), (418, 352), (494, 352), INK2)

    lantern(c, 270, 182, 11)
    lantern(c, 446, 172, 11)
    frame(c)
    return c


def stage2():
    c = Canvas(640, 360)
    sky(c, 300)
    sun(c, 96, 58, 26)
    halftone(c, 120, 640, 14, 96)

    # river band + warehouse silhouettes
    c.rect(0, 190, 640, 300, SKY2)
    c.rect(0, 190, 640, 196, FAR)
    for i in range(8):
        y = 208 + i * 11
        c.rect(0, y, 640, y + 2, PAPER)
        c.rect((i * 83) % 640, y, (i * 83) % 640 + 90, y + 2, FAR)
    for x0, top, w, h in ((0, 150, 120, 70), (130, 166, 86, 54), (232, 144, 120, 76),
                          (398, 160, 74, 60), (486, 138, 154, 82)):
        c.rect(x0, top, x0 + w, top + h, SMOKE)
        c.rect(x0, top, x0 + w, top + 5, INK2)
        for wx in range(x0 + 6, x0 + w - 6, 16):
            c.rect(wx, top + 12, wx + 8, top + 26, INK2)
            c.rect(wx + 1, top + 13, wx + 7, top + 21, LAMP)

    # wharf deck
    c.rect(0, 300, 640, 360, WOOD)
    c.rect(0, 300, 640, 304, INK)
    for i in range(9):
        c.rect(i * 74, 304, i * 74 + 2, 360, WOOD_LT)
    for i in range(3):
        c.rect(0, 316 + i * 14, 640, 319 + i * 14, INK2)
    for x in (26, 214, 402, 590):
        c.rect(x, 292, x + 12, 360, INK)
        c.rect(x + 2, 294, x + 10, 360, WOOD_LT)

    # cargo: stacked crates, stencilled 76
    def crate(x, y, w, h, lid=True):
        c.rect(x - 2, y - 2, x + w + 2, y + h + 2, INK)
        c.rect(x, y, x + w, y + h, WOOD)
        c.rect(x, y, x + w, y + 6, WOOD_LT)
        for i in range(1, 3):
            c.rect(x, y + i * h // 3, x + w, y + i * h // 3 + 2, INK2)
        c.rect(x + 6, y + 10, x + w - 6, y + h - 6, WOOD_LT)
        c.rect(x + 8, y + 12, x + w - 8, y + h - 8, WOOD)
        text_center(c, x + w // 2, y + h // 2 - 7, "76", 2, PAPER)

    crate(438, 240, 64, 60)
    crate(510, 240, 64, 60)
    crate(474, 184, 64, 56)
    crate(548, 262, 52, 38)
    crate(402, 268, 40, 32)

    # crane: ink lines, hook and rope
    c.rect(596, 96, 606, 300, INK)
    c.rect(470, 108, 606, 116, INK)
    for i in range(5):
        c.line(474 + i * 26, 116, 500 + i * 26, 140, 3, INK)
    c.rect(478, 116, 481, 210, INK)
    c.rect(470, 210, 489, 218, BRASS)
    c.tri((470, 218), (489, 218), (479, 232), BRASS)

    # runner on the dock, rifle slung
    figure(c, 360, 318, 146, stride=1)
    c.tri((336, 318), (306, 350), (370, 350), INK2)

    # harbour lamp on its own post
    c.rect(250, 150, 255, 190, INK)
    c.rect(250, 150, 278, 154, INK)
    lantern(c, 268, 168, 12)
    frame(c)
    return c


def stage3():
    c = Canvas(640, 360)
    c.rect(0, 0, 640, 110, WINDOW)
    c.rect(0, 110, 640, 190, LAMP)
    c.rect(0, 190, 640, 300, PAPER)
    c.rect(0, 300, 640, 360, PAPER2)

    # low sun and its rings, subject side
    c.disc(498, 156, 84, BRASS)
    c.disc(498, 156, 78, WHITE)
    c.disc(498, 156, 66, MOON)
    for i in range(16):
        a = i * pi / 8
        c.line(498 + cos(a) * 92, 156 + sin(a) * 92,
               498 + cos(a) * 110, 156 + sin(a) * 110, 3, BRASS)

    halftone(c, 300, 640, 14, 90)

    # far bank skyline + river
    for x0, top, w in ((300, 174, 40), (344, 160, 30), (378, 178, 36),
                       (418, 166, 34), (456, 182, 42), (502, 170, 30),
                       (536, 184, 46), (586, 174, 40)):
        c.rect(x0, top, x0 + w, 214, SMOKE)
        c.rect(x0, top, x0 + w, top + 4, INK2)
    c.rect(0, 214, 640, 300, SKY2)
    c.rect(0, 214, 640, 220, FAR)
    for i in range(7):
        y = 228 + i * 10
        c.rect(0, y, 640, y + 2, PAPER)
        c.rect((i * 97) % 640, y, (i * 97) % 640 + 120, y + 2, FAR)

    # embankment + street
    c.rect(0, 300, 640, 360, PAPER2)
    c.rect(0, 300, 640, 304, INK)
    for i in range(9):
        c.rect(i * 74, 306, i * 74 + 2, 360, PAPER)
    for i in range(3):
        c.rect(0, 320 + i * 12, 640, 322 + i * 12, PAPER2)

    # two runners, backs to camera, walking into the light
    c.tri((380, 318), (360, 348), (416, 348), INK2)
    c.tri((500, 318), (480, 348), (536, 348), INK2)
    figure(c, 392, 330, 132, scarf=CRIMSON, stride=1, tail=1)
    figure(c, 508, 330, 126, coat=BOSS, lt=BOSS_LT, dk=PLAYER_DK, scarf=GOLD,
           stride=-1, gun=False, tail=1)

    # torn handbill / petals drifting, no text
    for x, y, w, h in ((340, 96, 9, 12), (362, 124, 7, 10), (520, 88, 8, 11),
                       (556, 120, 6, 9), (300, 142, 7, 9)):
        c.rect(x - 1, y - 1, x + w + 1, y + h + 1, INK)
        c.rect(x, y, x + w, y + h, PAPER)

    frame(c, accent=GOLD)
    return c


SCENES = {
    "story_stage1_card": stage1,
    "story_stage2_card": stage2,
    "story_ending": stage3,
}


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    for name, build in SCENES.items():
        path = os.path.join(OUT_DIR, name + ".png")
        write_png(path, build())
        canvas = build()
        opaque = sum(1 for i in range(3, len(canvas.buf), 4) if canvas.buf[i])
        print("%-20s 640x360  opaque %.1f%%" % (name, 100.0 * opaque / (640 * 360)))


if __name__ == "__main__":
    main()
