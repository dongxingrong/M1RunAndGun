#!/usr/bin/env python3
"""Offline C# sanity check for the Unity project (no Unity / no Roslyn in the sandbox).

This is NOT a compiler. It catches the mistakes that actually happened in this repo when the
editor was unavailable:

  1. unbalanced braces / parentheses / brackets, with the line of the first mismatch
  2. unmatched #if / #endif blocks
  3. `Type.Member` references where the member name never appears in the file that declares the
     type (typo / renamed / forgotten accessor), for the types this batch touches
  5. `ui_*` string literals that do not resolve to a PNG under Assets/Resources/Art/UI
  6. every .cs file compiles to a class or enum (catches truncated files)

Usage: python3 Tools/verify_cs.py
Exit code 0 = all checks pass.
"""

import os
import re
import sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
SCRIPT_DIR = os.path.join(ROOT, "Assets", "Scripts")
UI_DIR = os.path.join(ROOT, "Assets", "Resources", "Art", "UI")


# ---------------------------------------------------------------- lexing


def strip_code(source):
    """Remove comments and literals while keeping newlines so line numbers stay valid."""
    out = []
    i = 0
    n = len(source)
    state = "code"
    while i < n:
        c = source[i]
        nxt = source[i + 1] if i + 1 < n else ""
        if state == "code":
            if c == "/" and nxt == "/":
                state = "line"
                out.append("  ")
                i += 2
                continue
            if c == "/" and nxt == "*":
                state = "block"
                out.append("  ")
                i += 2
                continue
            if c == "@" and nxt == '"':
                state = "verbatim"
                out.append("  ")
                i += 2
                continue
            if c == '"':
                state = "string"
                out.append(" ")
                i += 1
                continue
            if c == "'":
                state = "char"
                out.append(" ")
                i += 1
                continue
            out.append(c)
            i += 1
            continue
        if state == "line":
            out.append("\n" if c == "\n" else " ")
            if c == "\n":
                state = "code"
            i += 1
            continue
        if state == "block":
            if c == "*" and nxt == "/":
                out.append("  ")
                i += 2
                state = "code"
                continue
            out.append("\n" if c == "\n" else " ")
            i += 1
            continue
        if state == "verbatim":
            if c == '"' and nxt == '"':
                out.append("  ")
                i += 2
                continue
            if c == '"':
                out.append(" ")
                i += 1
                state = "code"
                continue
            out.append("\n" if c == "\n" else " ")
            i += 1
            continue
        if state in ("string", "char"):
            if c == "\\":
                out.append("  ")
                i += 2
                continue
            if (state == "string" and c == '"') or (state == "char" and c == "'"):
                out.append(" ")
                i += 1
                state = "code"
                continue
            out.append("\n" if c == "\n" else " ")
            i += 1
            continue
    return "".join(out)


def line_of(text, index):
    return text.count("\n", 0, index) + 1


def cs_files():
    files = []
    for base in (os.path.join(ROOT, "Assets", "Scripts"), os.path.join(ROOT, "Assets", "Editor")):
        for dirpath, _, names in os.walk(base):
            for name in names:
                if name.endswith(".cs"):
                    files.append(os.path.join(dirpath, name))
    return sorted(files)


# ---------------------------------------------------------------- checks


def check_balance(path, code, problems):
    stack = []
    pairs = {")": "(", "]": "[", "}": "{"}
    for i, c in enumerate(code):
        if c in "([{":
            stack.append((c, i))
        elif c in ")]}":
            if not stack:
                problems.append("%s: unmatched '%s' at line %d" % (path, c, line_of(code, i)))
                return
            opener, pos = stack.pop()
            if opener != pairs[c]:
                problems.append("%s: '%s' at line %d closes '%s' from line %d"
                                % (path, c, line_of(code, i), opener, line_of(code, pos)))
                return
    if stack:
        opener, pos = stack[-1]
        problems.append("%s: unclosed '%s' from line %d" % (path, opener, line_of(code, pos)))


def check_directives(path, raw, problems):
    depth = 0
    for number, line in enumerate(raw.splitlines(), 1):
        token = line.strip()
        if token.startswith("#if"):
            depth += 1
        elif token.startswith("#endif"):
            depth -= 1
            if depth < 0:
                problems.append("%s: #endif without #if at line %d" % (path, number))
                depth = 0
        elif token.startswith("#elif") or token.startswith("#else"):
            if depth == 0:
                problems.append("%s: #%s without #if at line %d"
                                % (path, token.split()[0][1:], number))
    if depth:
        problems.append("%s: %d #if without #endif" % (path, depth))


def find_type_files(codes):
    """Map every declared type name to its file path."""
    types = {}
    pattern = re.compile(r"\b(?:class|struct|enum|interface)\s+([A-Za-z_]\w*)")
    for path, code in codes.items():
        for match in pattern.finditer(code):
            types.setdefault(match.group(1), path)
    return types


def members_of(code, type_name):
    """Names declared inside a type body (fields, properties, methods, enum values)."""
    match = re.search(r"\b(?:class|struct|enum|interface)\s+" + re.escape(type_name) + r"\b[^{]*\{",
                      code)
    if not match:
        return None
    start = match.end() - 1
    depth = 0
    end = len(code)
    for i in range(start, len(code)):
        if code[i] == "{":
            depth += 1
        elif code[i] == "}":
            depth -= 1
            if depth == 0:
                end = i
                break
    body = code[start + 1:end]
    return set(re.findall(r"\b([A-Za-z_]\w*)\b", body))


def check_references(codes, types, problems):
    """Type.Member references must at least appear in the declaring file."""
    aliases = {
        ("Hud.cs", "Root"): "GameRoot",
        ("Hud.cs", "world"): "SimWorld",
        ("Hud.cs", "p"): "SimPlayer",
        ("PauseMenu.cs", "Root"): "GameRoot",
        ("PauseMenu.cs", "entry"): "RebindEntry",
        ("GameRoot.cs", "world"): "SimWorld",
        ("GameRoot.cs", "pauseMenu"): "PauseMenu",
        ("GameRoot.cs", "hud"): "Hud",
        ("GameRoot.cs", "cameraRig"): "CameraRig",
        ("GameRoot.cs", "parallax"): "ParallaxCity",
        ("GameRoot.cs", "pickupView"): "PickupView",
        ("GameRoot.cs", "particles"): "ParticleFx",
        ("GameRoot.cs", "sfx"): "SfxPlayer",
        ("GameRoot.cs", "fx"): "FxView",
        ("GameRoot.cs", "bloodView"): "BloodView",
        ("GameRoot.cs", "gateView"): "ArenaGateView",
        ("GameRoot.cs", "levelRoot"): "Transform",
    }
    known = set(types)
    for path, code in codes.items():
        short = os.path.basename(path)
        for match in re.finditer(r"\b([A-Z][A-Za-z0-9_]*)\s*\.\s*([A-Za-z_]\w*)", code):
            owner, member = match.group(1), match.group(2)
            owner = aliases.get((short, owner), owner)
            if owner not in known:
                continue
            declared_in = types[owner]
            declared_code = codes.get(declared_in)
            if declared_code is None:
                continue
            names = members_of(declared_code, owner)
            if names is None or member in names:
                continue
            problems.append("%s: %s.%s not found in %s (line %d)"
                            % (short, owner, member, os.path.basename(declared_in),
                               line_of(code, match.start())))


def check_ui_literals(raw, problems):
    if not os.path.isdir(UI_DIR):
        problems.append("missing Assets/Resources/Art/UI")
        return
    present = set(name[:-4] for name in os.listdir(UI_DIR) if name.endswith(".png"))
    pattern = re.compile(r'"((?:ui_)[a-z0-9_]+)"')
    seen = set()
    for path, code in raw.items():
        for match in pattern.finditer(code):
            name = match.group(1)
            if name.endswith("_"):
                continue
            seen.add(name)
            if name not in present:
                problems.append("%s: UI literal '%s' has no PNG" % (os.path.basename(path), name))
    print("UI literals referenced: %d, PNGs on disk: %d" % (len(seen), len(present)))

    story_dir = os.path.join(ROOT, "Assets", "Resources", "Art", "Story")
    story = set(name[:-4] for name in os.listdir(story_dir) if name.endswith(".png")) \
        if os.path.isdir(story_dir) else set()
    story_pattern = re.compile(r'"((?:story_)[a-z0-9_]+)"')
    story_seen = set()
    for path, code in raw.items():
        for match in story_pattern.finditer(code):
            name = match.group(1)
            story_seen.add(name)
            if name not in story:
                problems.append("%s: story literal '%s' has no PNG" % (os.path.basename(path), name))
    print("story literals referenced: %d, plates on disk: %d" % (len(story_seen), len(story)))

    font = os.path.join(ROOT, "Assets", "Resources", "Fonts", "GgcPress.ttf")
    if not os.path.exists(font):
        problems.append("missing Assets/Resources/Fonts/GgcPress.ttf")
    else:
        print("UI font: GgcPress.ttf")


def main():
    files = cs_files()
    if not files:
        print("no .cs files found")
        return 1

    raw = {}
    codes = {}
    for path in files:
        text = open(path, encoding="utf-8").read()
        raw[path] = text
        codes[path] = strip_code(text)

    problems = []
    for path in files:
        check_balance(path, codes[path], problems)
        check_directives(path, raw[path], problems)

    types = find_type_files(codes)
    check_references(codes, types, problems)
    check_ui_literals(raw, problems)

    for path in files:
        if not re.search(r"\b(class|struct|enum|interface)\s+\w+", codes[path]):
            problems.append("%s: no type declaration" % os.path.basename(path))

    print("%d .cs files, %d types declared" % (len(files), len(types)))
    if problems:
        print("%d problem(s):" % len(problems))
        for problem in problems:
            print("  " + problem)
        return 1

    print("0 problem(s)")
    print("note: syntax / reference sanity only, not a Roslyn compile")
    return 0


if __name__ == "__main__":
    sys.exit(main())
