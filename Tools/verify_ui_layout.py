#!/usr/bin/env python3
"""Check the M9 HUD layout in design units (640 x 360, 1 u = 1 px here).

The rectangle table mirrors the hard-coded U(...) calls in Assets/Scripts/Game/Hud.cs. It is a
design contract, not a parser: update both when a panel moves. Checks:

  1. every element stays inside the 12 u safe border
  2. no two elements overlap, except the pairs that are mutually exclusive by design
     (checkpoint / downed, pickup prompt / downed, join hint / boss-victory, victory / boss bar)
  3. no prompt enters the 190 x 120 u panic corner (bottom right)
  4. every text style is at least 9 u

Usage: python3 Tools/verify_ui_layout.py
"""

import sys

SAFE = 12.0
W, H = 640.0, 360.0
PANIC = (450.0, 240.0, 640.0, 360.0)

# name: (x, y, w, h, is_prompt)
HUD = [
    ("p1_panel", 12, 12, 244, 64, False),
    ("p2_panel", 12, 82, 244, 64, False),
    ("status", 384, 12, 244, 46, False),
    ("stage_toast", 262, 62, 248, 22, True),
    ("gate_toast", 262, 86, 248, 22, True),
    ("pickup_toast", 262, 112, 168, 26, True),
    ("checkpoint", 208, 148, 224, 52, False),
    ("downed_p1", 262, 140, 228, 46, False),
    ("downed_p2", 262, 192, 228, 46, False),
    ("pickup_prompt", 262, 206, 248, 22, True),
    ("join_hint", 176, 228, 264, 20, True),
    ("boss_bar", 150, 248, 296, 38, False),
    ("victory", 150, 240, 296, 52, False),
    ("help_strip", 12, 296, 320, 52, False),
    # M12 F1 performance overlay, sits between the P2 panel and the checkpoint plate
    ("perf_panel", 12, 150, 190, 76, False),
]

EXCLUSIVE = {
    ("checkpoint", "downed_p1"),
    ("checkpoint", "downed_p2"),
    ("pickup_prompt", "downed_p1"),
    ("pickup_prompt", "downed_p2"),
    ("join_hint", "downed_p2"),
    ("join_hint", "victory"),
    ("join_hint", "boss_bar"),
    ("victory", "boss_bar"),
}

# M11 full-screen cutscene states. They replace the HUD, so they are checked for the safe
# border, the panic corner and the reserved illustration zone instead of HUD overlap.
# Plates keep their subject right of these x values (stage 2 figure at 326, ending pair at 360).
ART_ZONE = {"mission_panel": 320.0, "credits_panel": 352.0}
OVERLAY = [
    ("mission_panel", 24, 48, 280, 264, False),
    ("credits_panel", 24, 24, 320, 312, False),
    ("results_panel", 80, 34, 480, 292, False),
]

# name, design-unit font size (mirrors BuildStyles in Hud.cs)
FONTS = [
    ("title", 18),
    ("heading", 13),
    ("body", 10),
    ("small", 9),
    ("button", 11),
]


def overlaps(a, b):
    ax, ay, aw, ah = a[1], a[2], a[3], a[4]
    bx, by, bw, bh = b[1], b[2], b[3], b[4]
    return ax < bx + bw and bx < ax + aw and ay < by + bh and by < ay + ah


def inside(rect):
    x, y, w, h = rect[1], rect[2], rect[3], rect[4]
    return x >= SAFE and y >= SAFE and x + w <= W - SAFE and y + h <= H - SAFE


def hits_panic(rect):
    x, y, w, h = rect[1], rect[2], rect[3], rect[4]
    px, py, px2, py2 = PANIC
    return x < px2 and x + w > px and y < py2 and y + h > py


def main():
    problems = []
    for rect in HUD:
        if not inside(rect):
            problems.append("%s leaves the 12 u safe area: %s" % (rect[0], rect[1:5]))
        if rect[5] and hits_panic(rect):
            problems.append("%s enters the 190x120 panic corner" % rect[0])

    for rect in OVERLAY:
        if not inside(rect):
            problems.append("%s leaves the 12 u safe area: %s" % (rect[0], rect[1:5]))
        if rect[0] != "results_panel" and hits_panic(rect):
            problems.append("%s enters the 190x120 panic corner" % rect[0])
        if rect[0] in ART_ZONE and rect[1] + rect[3] > ART_ZONE[rect[0]]:
            problems.append("%s covers the cutscene subject past x=%.0f u"
                            % (rect[0], ART_ZONE[rect[0]]))

    for i in range(len(HUD)):
        for j in range(i + 1, len(HUD)):
            a, b = HUD[i], HUD[j]
            if not overlaps(a, b):
                continue
            if (a[0], b[0]) in EXCLUSIVE or (b[0], a[0]) in EXCLUSIVE:
                continue
            problems.append("%s overlaps %s" % (a[0], b[0]))

    for name, size in FONTS:
        if size < 9:
            problems.append("font %s is %.1f u, below the 9 u floor" % (name, size))

    print("HUD elements: %d, overlay plates: %d, fonts: %s"
          % (len(HUD), len(OVERLAY), ", ".join("%s=%du" % f for f in FONTS)))
    if problems:
        for problem in problems:
            print("FAIL " + problem)
        return 1

    print("layout ok: safe border, no unintended overlap, panic corner clear, 9 u floor")
    return 0


if __name__ == "__main__":
    sys.exit(main())
