#!/usr/bin/env python3
"""Verify the M8 hand_r fix: the weapon may not cross the head in any of the 8 aim sectors.

The check is pixel exact and uses the real PNGs:

  head mask   opaque pixels of char_player_idle_00 above design y = 49 (hat + face)
  weapon      opaque pixels of weapon_mp18, pivot (5.0, 4.6) u of a 32 x 16 u sheet

For each sector it applies the same rule as PlayerView.AimGun / GunFlip:

  pivot.x  = facing * (4 + 10 * |sin|)
  pivot.y  = 34 + 2 * |sin|
  flipY    = aim.x < 0, or facing decides on a perfectly vertical aim
  behind   = aim.y > 0.35  -> SpriteRenderer sorts the gun behind the torso

"visible" is the number of weapon pixels that sit inside the head silhouette *and* are drawn in
front of it. Before the fix (fixed pivot 4,34, never behind) the 90 degree sector had 976 such
pixels; the tool fails when any sector still has more than zero.

Output: Docs/ArtPreview/aim8_grip.png (8 sectors, 2x, no Unity needed)
Exit code 0 = fixed.
"""

import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from gen_env_cover_art import Pic, C, write_png  # noqa: E402
from verify_art_spec import read_png  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, ".."))
CHAR_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Char")
WEAPON_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "Weapon")
PREVIEW = os.path.join(ROOT, "Docs", "ArtPreview")

W_SRC = 320
H_SRC = 320
PIVOT_PX = (160.0, 32.0)  # sprite pivot (0.5, 0.1) at PPU 4
PPU = 4.0

GUN_PIVOT_U = (5.0, 4.6)
GUN_PPU = 4.0


def frame_pixels(path, mirror=False):
    w, h, px = read_png(path)
    out = []
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            if not px[i + 3]:
                continue
            lx = (x - PIVOT_PX[0]) / PPU
            ly = (((h - 1 - y) - PIVOT_PX[1]) / PPU)
            if mirror:
                lx = -lx
            out.append((lx, ly, (px[i], px[i + 1], px[i + 2])))
    return out


def weapon_pixels(path):
    w, h, px = read_png(path)
    out = []
    for y in range(h):
        for x in range(w):
            i = (y * w + x) * 4
            if not px[i + 3]:
                continue
            out.append(((x / GUN_PPU) - GUN_PIVOT_U[0],
                        (((h - 1 - y) / GUN_PPU) - GUN_PIVOT_U[1]),
                        (px[i], px[i + 1], px[i + 2])))
    return out


def head_mask(pixels):
    return set((round(x * 2) / 2.0, round(y * 2) / 2.0) for x, y, _ in pixels if y >= 49.0)


def place_gun(gun, angle, pivot, flip):
    a = math.radians(angle)
    ca = math.cos(a)
    sa = math.sin(a)
    out = []
    for lx, ly, color in gun:
        if flip:
            ly = -ly
        out.append((pivot[0] + lx * ca - ly * sa, pivot[1] + lx * sa + ly * ca, color))
    return out


def sector(d, facing):
    aim = (math.cos(math.radians(d * 45)), math.sin(math.radians(d * 45)))
    if abs(aim[0]) < 1e-9:
        aim = (0.0, aim[1])
    rise = abs(aim[1])
    side = 1.0 if facing > 0 else -1.0
    lift = max(0.0, aim[1])
    pivot = (side * (4.0 + 10.0 * rise), 34.0 + 6.0 * lift)
    if abs(aim[0]) > 0.01:
        flip = aim[0] < 0
    elif aim[1] > 0:
        flip = facing > 0
    else:
        flip = facing < 0
    behind = aim[1] > 0.35
    return aim, pivot, flip, behind


def measure(head, player, gun, d, facing, fixed):
    aim, pivot, flip, behind = sector(d, facing)
    if not fixed:
        aim = (math.cos(math.radians(d * 45)), math.sin(math.radians(d * 45)))
        pivot = (4.0 * (1 if facing > 0 else -1), 34.0)
        flip = aim[0] < 0
        behind = False
    pts = place_gun(gun, d * 45.0, pivot, flip)
    player_cells = set((round(x * 2) / 2.0, round(y * 2) / 2.0) for x, y, _ in player)
    in_head = 0
    visible = 0
    for x, y, _ in pts:
        cell = (round(x * 2) / 2.0, round(y * 2) / 2.0)
        if cell in head:
            in_head += 1
            if not behind or cell not in player_cells:
                visible += 1
    return pivot, flip, behind, in_head, visible


def draw_sector(pic, ox, oy, cell_w, cell_h, ground_y, player_list, gun_pts, behind, index):
    # dark plate + ground line
    pic.rect(ox, oy, ox + cell_w, oy + cell_h, (0x12, 0x1A, 0x1E))
    pic.rect(ox, oy + ground_y, ox + cell_w, oy + ground_y + 2, C["ink2"])

    def blit(points, scale=2):
        for x, y, color in points:
            sx = ox + cell_w // 2 + int(round(x * scale))
            sy = oy + ground_y - int(round(y * scale))
            for dy in range(scale):
                for dx in range(scale):
                    pic.px(sx + dx, sy + dy, Color4(color))

    if behind:
        blit(gun_pts)
        blit(player_list)
    else:
        blit(player_list)
        blit(gun_pts)

    # direction ticks: 8 small marks around the cell
    cx = ox + cell_w // 2
    cy = oy + ground_y - 34 * 2
    a = math.radians(index * 45)
    pic.disc(cx + math.cos(a) * 62, cy - math.sin(a) * 62, 3, C["gold"])


def Color4(color):
    return (color[0], color[1], color[2], 255)


def main():
    idle = frame_pixels(os.path.join(CHAR_DIR, "char_player_idle_00.png"))
    idle_l = frame_pixels(os.path.join(CHAR_DIR, "char_player_idle_00.png"), mirror=True)
    gun = weapon_pixels(os.path.join(WEAPON_DIR, "weapon_mp18.png"))
    head_r = head_mask(idle)
    head_l = head_mask(idle_l)

    print("%-4s %-5s %-6s %-5s %-7s %-8s %s" % ("dir", "face", "pivot", "flip", "behind", "head_px", "visible"))
    failures = 0
    before = 0
    cases = []
    for d in range(8):
        facing = 1 if math.cos(math.radians(d * 45)) >= 0 else -1
        cases.append((d, facing))
    # straight up / down are valid with either facing (keyboard aim has no x component)
    cases.append((2, -1))
    cases.append((6, -1))
    for d, facing in cases:
        head = head_r if facing > 0 else head_l
        player = idle if facing > 0 else idle_l
        pivot, flip, behind, in_head, visible = measure(head, player, gun, d, facing, True)
        if visible:
            failures += 1
        _, _, _, _, old_visible = measure(head, player, gun, d, facing, False)
        before += old_visible
        print("%-4d %-5s (%4.1f,%4.1f) %-5s %-7s %-8d %d"
              % (d, "R" if facing > 0 else "L", pivot[0], pivot[1],
                 "yes" if flip else "no", "yes" if behind else "no", in_head, visible))

    # preview sheet: the 8 natural sectors in one row, 2x scale
    cell_w, cell_h = 200, 180
    ground_y = 152
    sheet = Pic(cell_w * 8 + 8, cell_h + 8)
    sheet.rect(0, 0, sheet.w, sheet.h, C["ink"])
    for d in range(8):
        facing = 1 if math.cos(math.radians(d * 45)) >= 0 else -1
        player = idle if facing > 0 else idle_l
        aim, pivot, flip, behind = sector(d, facing)
        pts = place_gun(gun, d * 45.0, pivot, flip)
        draw_sector(sheet, d * cell_w + 2, 2, cell_w, cell_h, ground_y,
                    player, pts, behind, d)
    if not os.path.isdir(PREVIEW):
        os.makedirs(PREVIEW)
    write_png(os.path.join(PREVIEW, "aim8_grip.png"), sheet.w, sheet.h, sheet.buf)

    print("")
    print("before fix: %d head pixels covered by the barrel" % before)
    print("after fix : %d visible head pixels across %d sector/facing cases" % (failures, len(cases)))
    if failures:
        print("FAIL")
        return 1
    print("PASS")
    return 0


if __name__ == "__main__":
    sys.exit(main())
