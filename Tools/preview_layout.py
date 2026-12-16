#!/usr/bin/env python3
"""Offline layout preview for the M3 slice (no Unity available in the build environment).

Draws the same numbers used by Assets/Scripts/Game/LevelM3.cs and Core/EncounterDirector.cs in
design space (640x360 camera window, ground at design y = 318), so zone lengths, platform
reachability, checkpoint spacing, the arena gate and spawn positions can be eyeballed before
opening the editor.

Output: /tmp/preview_m3.png (5100 x 360 design units, 1 px = 1 u)
"""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen_placeholder_art import Canvas, write_png  # noqa: E402

W = 5100
H = 360
GROUND_DESIGN_Y = 318

SKY = (0x08, 0x23, 0x2A)
FAR = (0x2C, 0x65, 0x68)
BRICK = (0x7A, 0x3B, 0x32)
BRICK_DK = (0x4E, 0x24, 0x1F)
PLASTER = (0xA8, 0x80, 0x4F)
WOOD = (0x8A, 0x5A, 0x32)
WOOD_LT = (0xB4, 0x7C, 0x48)
IRON = (0x3E, 0x45, 0x4E)
INK = (0x14, 0x10, 0x0E)
PAPER = (0xF3, 0xE5, 0xCB)
CRIMSON = (0xC8, 0x32, 0x2B)
LAMP = (0xF6, 0xC8, 0x77)
GOLD = (0xE8, 0xB4, 0x4A)
JADE = (0x2E, 0x8C, 0x74)

canvas = Canvas(W, H)


def rect(x0, y0, x1, y1, color):
    for y in range(max(0, int(y0)), min(H, int(y1))):
        for x in range(max(0, int(x0)), min(W, int(x1))):
            canvas._set(x, y, color)


def frame(x0, y0, x1, y1, color, t=2):
    rect(x0, y0, x1, y0 + t, color)
    rect(x0, y1 - t, x1, y1, color)
    rect(x0, y0, x0 + t, y1, color)
    rect(x1 - t, y0, x1, y1, color)


def design(y):
    """World y -> design/screen row."""
    return GROUND_DESIGN_Y - y


# sky + zone tint bands
rect(0, 0, W, H, SKY)
rect(0, design(0), W, H, BRICK_DK)
rect(0, design(0), W, design(0) + 5, WOOD_LT)

ZONES = [("ALLEY", 0, 1300), ("STREET", 1300, 2700), ("BAR", 2700, 3900), ("PLAZA", 3900, 5100)]
ZONE_TINT = [(0x2C, 0x65, 0x68), (0x7A, 0x3B, 0x32), (0x4E, 0x24, 0x1F), (0xA8, 0x80, 0x4F)]
for (name, x0, x1), tint in zip(ZONES, ZONE_TINT):
    rect(x0, design(296), x1, design(0), tint)
    rect(x0, design(296), x1, design(296) + 2, INK)
    frame(x0, 0, x1, H, INK, 2)

# backdrops start at the zone boundary; alley keeps the parallax facades
for x0, x1 in ((1300, 2700), (2700, 3900), (3900, 5100)):
    rect(x0, design(250), x1, design(0), BRICK)

PLATFORMS = [
    (270, 48, 160), (450, 92, 140), (630, 60, 140), (760, 116, 130), (295, 146, 90),
    (910, 84, 100), (1150, 70, 120),
    (1420, 96, 150), (1600, 70, 120), (1820, 120, 150), (2050, 88, 160), (2280, 124, 150),
    (2480, 76, 130), (2640, 110, 110),
    (2860, 42, 90), (3180, 46, 90), (3350, 150, 220), (3560, 112, 180), (3700, 64, 140),
    (4060, 96, 140), (4340, 150, 160), (4700, 110, 180), (4960, 96, 140),
]
for cx, top, w in PLATFORMS:
    rect(cx - w / 2, design(top), cx + w / 2, design(top) + 12, WOOD)
    rect(cx - w / 2, design(top), cx + w / 2, design(top) + 3, WOOD_LT)
    frame(cx - w / 2, design(top), cx + w / 2, design(top) + 12, INK)

SOLIDS = [
    (360, 18, 60, 36), (820, 22, 64, 44), (655, 13, 60, 26),
    (1920, 24, 200, 48), (2280, 20, 62, 40),
    (3040, 27, 320, 54), (3580, 20, 60, 40),
    (4460, 30, 110, 60), (4870, 30, 110, 60),
]
for cx, cy, w, h in SOLIDS:
    rect(cx - w / 2, design(cy + h / 2), cx + w / 2, design(cy - h / 2), WOOD)
    frame(cx - w / 2, design(cy + h / 2), cx + w / 2, design(cy - h / 2), INK)

CRATES = [(580, 60, 40), (1165, 60, 40), (3300, 60, 40), (3540, 60, 40)]
for cx, w, h in CRATES:
    rect(cx - w / 2, design(h), cx + w / 2, design(0), WOOD)
    frame(cx - w / 2, design(h), cx + w / 2, design(0), INK)

for cx, w, h in ((2210, 54, 46), (2555, 54, 46), (4050, 54, 46)):
    rect(cx - w / 2, design(h), cx + w / 2, design(0), IRON)
    frame(cx - w / 2, design(h), cx + w / 2, design(0), INK)

for cx, w, h in ((3780, 60, 52), (4700, 64, 56)):
    rect(cx - w / 2, design(h), cx + w / 2, design(0), BRICK)
    frame(cx - w / 2, design(h), cx + w / 2, design(0), INK)

BARRELS = [1460, 1492, 1524, 2450, 2482, 2705, 2737, 4610, 4642, 4985]
for cx in BARRELS:
    rect(cx - 13, design(36), cx + 13, design(0), IRON)
    rect(cx - 13, design(30), cx + 13, design(26), CRIMSON)
    frame(cx - 13, design(36), cx + 13, design(0), INK)

# arena portcullis at x=4320
rect(4292, design(330), 4348, design(0), IRON)
frame(4292, design(330), 4348, design(0), GOLD)
for bx in range(4300, 4345, 9):
    rect(bx, design(330), bx + 3, design(0), INK)

# checkpoints
for i, x in enumerate((70, 1330, 2740, 3940, 4210, 4364)):
    rect(x - 20, design(4), x + 20, design(0), GOLD if i else CRIMSON)
    rect(x + 18, design(52), x + 21, design(0), INK)
    rect(x + 21, design(52), x + 47, design(38), GOLD if i else CRIMSON)

# camera windows at each zone entry + the two clamp extremes
for cam_x, tint in ((320, PAPER), (1450, PAPER), (3000, PAPER), (4300, PAPER), (4780, LAMP)):
    frame(cam_x - 320, 0, cam_x + 320, H, tint, 1)

# spawn markers from EncounterDirector
SPAWNS = [
    (445, "T"), (490, "T"), (300, "G"), (470, "G"), (520, "T"), (700, "T"), (745, "T"), (880, "G"),
    (985, "D"), (1035, "D"), (1100, "G"), (1210, "T"), (1245, "T"), (1275, "K"),
    (1620, "T"), (1655, "T"), (1690, "T"), (1740, "G"), (1780, "G"),
    (2060, "D"), (2110, "D"), (2160, "T"), (2190, "T"),
    (2230, "G"), (2330, "G"), (2380, "T"), (2400, "T"),
    (2340, "K"), (2370, "K"), (2410, "G"), (2600, "G"), (2620, "T"), (2650, "T"), (2675, "K"),
    (2950, "K"), (3010, "K"), (3230, "T"), (3262, "T"), (3300, "G"), (3332, "G"),
    (3380, "D"), (3420, "D"), (3460, "K"), (3485, "K"),
    (3590, "G"), (3630, "G"), (3500, "K"), (3520, "K"),
    (3640, "G"), (3680, "G"), (3715, "G"), (3740, "T"), (3770, "T"),
    (3835, "T"), (3860, "T"), (3885, "T"), (3905, "K"), (3925, "K"),
    (4110, "D"), (4140, "D"), (4180, "G"), (4310, "T"), (4340, "T"), (4370, "G"), (4390, "K"),
    (4560, "T"), (4950, "T"), (4760, "B"),
]
for x, tag in SPAWNS:
    color = CRIMSON if tag == "B" else (GOLD if tag in "GD" else JADE)
    rect(x - 3, design(56), x + 3, design(0), color)

# player start
rect(70 - 10, design(56), 70 + 10, design(0), PAPER)

write_png("/tmp/preview_m3.png", canvas)
print("preview written to /tmp/preview_m3.png")
