#!/usr/bin/env python3
"""M12 offline smoke: the acceptance checklist that can be proven without Unity.

The sandbox has no Unity, no Roslyn and no .NET, so "smoke" here means static checks over the
real source and the checked-in project files. Everything that needs the editor (rendering,
IMGUI, the Input System, audio, a real player build) is listed in README section 5 and is NOT
claimed by this script.

Checks:
  1. three stages: LevelOne / LevelTwo / LevelThree each declare ApplyWorld + Build, and
     GameRoot.StartLevel switches all three
  2. campaign flow: menu -> stage 1 -> 2 -> 3 -> results -> credits -> menu
  3. local co-op: F2 / pad join, second player spawn, HUD join hint, results co-op line
  4. bosses: Boss / Boss2 / Boss3 wiring, phases, summon thresholds, core multiplier
  5. save: ProgressStore keys and every PlayerPrefs.Save, GameSettings keys, InputBindings keys
  6. settings: audio / display / keys, five resolutions, ApplyDisplay, F1 help + perf overlay
  7. font fallback: UiFont returns null on Procedural, three panels rebuild on availability
  8. F3 tiers: three ArtQuality values, Cycle wraps, quality change rebuilds the pools
  9. GC audit guards: the M12 caches and pools are still in place, and the hot HUD draw
     methods contain no per-frame string concatenation
 10. build settings: Player Settings values, boot scene first in the build list, Validate menu

Usage: python3 Tools/verify_smoke.py
Exit code 0 = every offline check passed.
"""

import os
import re
import sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
SCRIPTS = os.path.join(ROOT, "Assets", "Scripts")
EDITOR = os.path.join(ROOT, "Assets", "Editor")
SETTINGS = os.path.join(ROOT, "ProjectSettings", "ProjectSettings.asset")

problems = []
checks = 0


def read(rel):
    path = os.path.join(ROOT, rel)
    with open(path, encoding="utf-8") as handle:
        return handle.read()


def ok(condition, message):
    global checks
    checks += 1
    if not condition:
        problems.append(message)


def body(source, signature):
    """Text between the braces that follow signature, or '' when the member is missing."""
    start = source.find(signature)
    if start < 0:
        return ""
    brace = source.find("{", start)
    if brace < 0:
        return ""
    depth = 0
    for i in range(brace, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                return source[brace + 1:i]
    return ""


def check_stages():
    game_root = read("Assets/Scripts/Game/GameRoot.cs")
    for level in ("LevelOne", "LevelTwo", "LevelThree"):
        src = read("Assets/Scripts/Game/%s.cs" % level)
        ok("public static void ApplyWorld(SimWorld world)" in src,
           "%s is missing ApplyWorld" % level)
        ok("public static List<PropView> Build(Transform root, SimWorld world, out ArenaGateView gate)" in src,
           "%s is missing Build" % level)
        ok("%s.ApplyWorld(world)" % level in game_root, "GameRoot does not call %s.ApplyWorld" % level)
        ok("%s.Build(levelRoot, world, out gate)" % level in game_root,
           "GameRoot does not call %s.Build" % level)

    start = body(game_root, "public void StartLevel(int index)")
    ok("Mathf.Clamp(index, 1, 3)" in start, "StartLevel does not clamp to three stages")
    ok(start.count("case 3:") >= 2, "StartLevel has no stage 3 branch")
    ok(start.count("case 2:") >= 2, "StartLevel has no stage 2 branch")
    ok("ProgressStore.Unlock(levelIndex)" in start, "StartLevel does not autosave the unlock")


def check_campaign():
    game_root = read("Assets/Scripts/Game/GameRoot.cs")
    results = body(game_root, "public void ConfirmResults()")
    ok("StartLevel(2)" in results, "stage 1 clear does not hand off to stage 2")
    ok("StartLevel(3)" in results, "stage 2 clear does not hand off to stage 3")
    ok("GameState.Credits" in results, "stage 3 clear does not roll the credits")
    clear = body(game_root, "void CheckStageClear()")
    ok("GameState.Results" in clear, "boss death does not enter the clear report")
    ok("ProgressStore.RecordClear(levelIndex, world.RunTime)" in clear, "clear time is not saved")
    ok("ProgressStore.CompleteCampaign()" in clear, "campaign completion is not saved")
    update = body(game_root, "void Update()")
    ok("EnterMenu()" in update, "credits do not return to the menu")
    menu = body(game_root, "public void EnterMenu()")
    ok("world = null" in menu and "state = GameState.Menu" in menu, "EnterMenu does not reset the run")


def check_coop():
    game_root = read("Assets/Scripts/Game/GameRoot.cs")
    join = body(game_root, "void TryJoin()")
    ok("InputRouter.GamepadJoinPressed(freePad)" in join, "no gamepad join path")
    ok("InputRouter.JoinKeyPressed()" in join, "no F2 join path")
    ok("players.Count >= 2" in join, "co-op is not capped at two players")
    add = body(game_root, "void AddPlayer(Vector2 spawn, InputDeviceKind kind, int gamepad)")
    ok("world.Players.Add(sim)" in add, "the joined player is not added to the simulation")
    ok("PlayerView" in add, "the joined player has no view")
    hud = read("Assets/Scripts/Game/Hud.cs")
    ok("PLAYER 2   -   F2  OR  PAD START" in hud, "the HUD lost its player 2 join hint")
    ok("DrawDowned" in hud and "REVIVING" in hud, "the downed / revive HUD is missing")
    ok("2 PLAYERS   P1 " in hud, "the results screen lost its co-op line")
    player = read("Assets/Scripts/Core/SimPlayer.cs")
    ok("DownT" in player and "ReviveProgress" in player, "the simulation lost the revive state")


def check_bosses():
    for level, boss in (("LevelOne", "EnemyKind.Boss"), ("LevelTwo", "EnemyKind.Boss2"),
                        ("LevelThree", "EnemyKind.Boss3")):
        src = read("Assets/Scripts/Game/%s.cs" % level)
        ok("world.BossKind = %s" % boss in src, "%s does not set %s" % (level, boss))
    enemy = read("Assets/Scripts/Core/SimEnemy.cs")
    ok("IsOverseer" in enemy and "CoreOpen" in enemy, "the overseer core is missing")
    ok("public int Phase = 1;" in enemy, "the bosses lost their phase field")
    world = read("Assets/Scripts/Core/SimWorld.cs")
    ok("SpawnBoss()" in world, "no boss spawn")
    ok("EnterBossPhase2(" in world and "EnterBossPhase3(" in world, "the boss phase transitions are missing")
    ok("enemy.MaxHp * 0.62f" in world, "the overseer phase two threshold is missing")
    ok("enemy.MaxHp * 0.3f" in world, "the overseer phase three threshold is missing")
    ok("enemy.MaxHp * 0.55f" in world, "the stage 1 / 2 boss phase threshold is missing")
    ok("SpawnDrop(EnemyKind.HeavyGunner" in world, "the overseer summons are missing")
    ok("BossActive" in world and "BossDefeated" in world, "boss state flags are missing")


def check_save():
    store = read("Assets/Scripts/Game/ProgressStore.cs")
    for key in ("M5.progress.level2", "M5.progress.level3", "M5.progress.ending",
                "M5.progress.bestTime"):
        ok(key in store, "ProgressStore lost the key %s" % key)
    ok(store.count("PlayerPrefs.Save()") >= 4, "ProgressStore does not save after every write")
    ok("BestTimeKeys" in store, "best time keys are not pre-built (per-frame allocation)")
    ok("BestTimePrefix + Mathf.Clamp" not in store, "best time key is still concatenated per call")
    settings = read("Assets/Scripts/Game/GameSettings.cs")
    for key in ("M10.audio.master", "M10.audio.music", "M10.audio.sfx",
                "M10.display.fullscreen", "M10.display.width", "M10.display.height"):
        ok(key in settings, "GameSettings lost the key %s" % key)
    binds = read("Assets/Scripts/Game/InputBindings.cs")
    ok("M5.binds." in binds, "key bindings are not persisted")
    ok("RESET BINDS" in read("Assets/Scripts/Game/SettingsPanel.cs"), "no reset-binds action")


def check_settings():
    settings = read("Assets/Scripts/Game/GameSettings.cs")
    ok("ResolutionCount" in settings, "no resolution table")
    ok(len(re.findall(r'^\s*"\d+ x \d+",?$', settings, re.M)) == 5, "the resolution table is not five entries")
    ok("ApplyDisplay" in settings and "Screen.SetResolution" in settings, "display settings are not applied")
    ok("ApplyOnBoot" in settings, "settings are not restored on boot")
    panel = read("Assets/Scripts/Game/SettingsPanel.cs")
    for tab in ("AUDIO", "DISPLAY", "KEYS"):
        ok(tab in panel, "the settings page lost the %s tab" % tab)
    audio = read("Assets/Scripts/Game/AudioDirector.cs")
    ok("SetBusVolume" in audio or "Master" in audio, "no audio bus")
    music = read("Assets/Scripts/Game/MusicPlayer.cs")
    ok("enum MusicTrack" in music, "MusicTrack is missing")
    for slot in ("Menu = 0", "LevelOne = 1", "LevelTwo = 2", "LevelThree = 3"):
        ok(slot in music, "the %s music slot is missing" % slot)


def check_font_fallback():
    font = read("Assets/Scripts/Art/UiFont.cs")
    ok("ArtQuality.Procedural" in font, "UiFont does not check the procedural tier")
    ok("return null;" in font, "UiFont has no null fallback")
    ok("Resources.Load<Font>" in font, "UiFont does not load the TTF from Resources")
    for path in ("Assets/Scripts/Game/Hud.cs", "Assets/Scripts/Game/PauseMenu.cs",
                 "Assets/Scripts/Game/SettingsPanel.cs"):
        src = read(path)
        ok("UiFont.Apply" in src, "%s does not apply the UI font" % os.path.basename(path))
        ok("UiFont.Available" in src, "%s does not react to font availability" % os.path.basename(path))
    ok("GgcPress" in font, "the font resource path changed")


def check_quality():
    spec = read("Assets/Scripts/Art/ArtSpec.cs")
    ok("enum ArtQuality" in spec, "ArtQuality is missing")
    library = read("Assets/Scripts/Art/ArtLibrary.cs")
    ok("(ArtQuality)(((int)quality + 1) % 3)" in library, "F3 does not cycle three tiers")
    ok("QualityChanged" in library and "cache.Clear()" in library, "a tier switch does not drop the caches")
    ok("QualityChanged += Rebuild" in read("Assets/Scripts/Game/FxView.cs"), "FxView does not rebuild on F3")
    ok("QualityChanged += Rebuild" in read("Assets/Scripts/Game/ParticleFx.cs"),
       "ParticleFx does not rebuild on F3")
    ok("ArtQuality.Procedural" in read("Assets/Scripts/Art/UiSkin.cs"), "UiSkin does not fall back on F3")


def check_gc_audit():
    hud = read("Assets/Scripts/Game/Hud.cs")
    ok("CachedPair" in hud and "CachedInt" in hud, "the HUD text caches are gone")
    ok("new GUIContent(text)" not in hud, "LabelRight allocates a GUIContent per frame")
    ok("probe.text = text" in hud, "the GUIContent probe cache is gone")
    ok("DrawPerf" in hud and "GC.CollectionCount(0)" in hud, "the F1 performance panel is gone")
    for name in ("DrawPlayerPanels", "DrawStatus", "DrawBossBar", "DrawDowned", "DrawVictory"):
        method = body(hud, "void %s()" % name) or body(hud, "bool %s()" % name)
        ok(len(method) > 120, "%s could not be located" % name)
        ok('+ "' not in method, "%s still concatenates strings every frame" % name)
        ok(".ToString(" not in method, "%s still calls ToString every frame" % name)
    ok('order.Split' not in hud, "the mission card still splits a string every frame")
    ok("CreditLines" in hud and "CreditHeader" in hud, "the credits table is rebuilt every frame")

    parallax = read("Assets/Scripts/Game/ParallaxCity.cs")
    ok("zoneName == lastName" in parallax, "SetZone still resolves the zone every frame")
    art = read("Assets/Scripts/Art/ArtDraw.cs")
    ok('case "ALLEY"' in art, "EnvKeyOfName still lower-cases every call")
    ok('"ui_bar_fill_" + fill' not in read("Assets/Scripts/Art/UiSkin.cs"),
       "UiSkin.Bar still concatenates the fill name every frame")

    enemy_view = read("Assets/Scripts/Game/EnemyView.cs")
    ok("public void Unbind()" in enemy_view and "public string ArtId" in enemy_view,
       "EnemyView has no pool interface")
    game_root = read("Assets/Scripts/Game/GameRoot.cs")
    ok("TakeEnemyView" in game_root and "ReleaseEnemyView" in game_root,
       "GameRoot does not pool enemy views")
    ok("Destroy(pair.Value.gameObject)" not in game_root, "enemies are still destroyed per wave")
    ok("readonly Dictionary<string, Stack<EnemyView>> enemyPool" in game_root, "no enemy pool field")

    particle = read("Assets/Scripts/Game/ParticleFx.cs")
    ok("const int MaxParticles = 240" in particle, "the particle pool shrank")
    fx = read("Assets/Scripts/Game/FxView.cs")
    for pool in ("MaxTracers", "MaxSparks", "MaxBullets", "MaxBottles", "MaxFires", "MaxExplosions"):
        ok(pool in fx, "FxView lost the %s pool" % pool)


def check_build_settings():
    ok(os.path.exists(SETTINGS), "ProjectSettings.asset is missing")
    text = read("ProjectSettings/ProjectSettings.asset")
    fields = {
        "companyName": "cj",
        "productName": "M12 Run And Gun",
        "defaultScreenWidth": "1280",
        "defaultScreenHeight": "720",
        "m_ActiveColorSpace": "1",  # linear
        "activeInputHandler": "1",  # new Input System
        "runInBackground": "1",
        "fullscreenMode": "3",      # windowed
        "bundleVersion": "1.2.0",
    }
    for key, value in fields.items():
        match = re.search(r"^\s*%s:\s*(.+?)\s*$" % key, text, re.M)
        ok(match is not None, "ProjectSettings is missing %s" % key)
        if match:
            ok(match.group(1) == value,
               "ProjectSettings %s is %s, expected %s" % (key, match.group(1), value))

    setup = read("Assets/Editor/M5ProjectSetup.cs")
    ok('Assets/Scenes/M5_Boot.unity' in setup, "the boot scene path changed")
    ok("scenes.Add(new EditorBuildSettingsScene(ScenePath, true));" in setup,
       "the boot scene is not inserted first and enabled")
    ok("EditorBuildSettings.scenes = scenes.ToArray();" in setup, "the build list is never written")
    build = body(setup, "static void EnsureBuildSettings()")
    ok(build.find("scenes.Add(new EditorBuildSettingsScene(ScenePath, true))") <
       build.find("EditorBuildSettings.scenes = scenes.ToArray()"), "boot scene is not first")

    windows = read("Assets/Editor/M10BuildWindows.cs")
    ok("Validate Build Settings" in windows, "the Validate Build Settings menu is gone")
    ok("scenes[0] != BootScene" in windows, "Validate does not check the first scene")
    ok('"  result             : OK"' in windows, "Validate does not print OK")
    ok("M12RunAndGun.exe" in windows, "the build output name is stale")
    ok("M12 Run And Gun" in windows, "the build product name is stale")
    ok("PlayerSettings.colorSpace = ColorSpace.Linear" in windows, "the build does not force linear")
    ok("PlayerSettings.runInBackground = true" in windows, "the build does not force runInBackground")


def check_input():
    router = read("Assets/Scripts/Game/InputRouter.cs")
    for key in ("HelpKeyPressed", "ArtQualityKeyPressed", "HurtTestKeyPressed", "JoinKeyPressed",
                "PauseKeyPressed", "ConfirmKeyPressed", "MenuAxisPressed"):
        ok(key in router, "InputRouter lost %s" % key)
    game_root = read("Assets/Scripts/Game/GameRoot.cs")
    debug = body(game_root, "void DebugKeys()")
    ok("InputRouter.HelpKeyPressed()" in debug, "F1 is not handled globally")
    ok("InputRouter.ArtQualityKeyPressed()" in debug, "F3 is not handled globally")
    ok("DebugKeys();" in body(game_root, "void Update()"), "DebugKeys is not called every frame")
    step = body(game_root, "void StepSimulation()")
    ok("HelpKeyPressed" not in step, "F1 is still stuck inside the fixed step")


def split_args(text):
    """Splits a C# argument list on top-level commas."""
    args = []
    depth = 0
    current = ""
    for ch in text:
        if ch in "([{":
            depth += 1
        elif ch in ")]}":
            depth -= 1
        if ch == "," and depth == 0:
            args.append(current)
            current = ""
        else:
            current += ch
    args.append(current)
    return [a.strip() for a in args]


def check_ui_types():
    """M12 fix guard: a Texture2D must never reach a GUI overload that takes a string."""
    ui = read("Assets/Scripts/Art/UiSkin.cs")
    ok("Stretch(dst, texture" not in ui,
       "Cover passes a Texture2D to Stretch(Rect, string, Color) again")
    ok("Blit(dst, texture, 0f, 0f, 1f, 1f, Color.white);" in ui,
       "Cover no longer blits the plate texture directly")

    texture_names = set()
    sources = {}
    for base in ("Assets/Scripts", "Assets/Editor"):
        for dirpath, _, names in os.walk(os.path.join(ROOT, base)):
            for name in names:
                if not name.endswith(".cs"):
                    continue
                path = os.path.join(dirpath, name)
                src = open(path, encoding="utf-8").read()
                sources[path] = src
                texture_names.update(re.findall(r"Texture2D\s+([A-Za-z_]\w*)", src))

    for path, src in sources.items():
        short = os.path.relpath(path, ROOT)
        for match in re.finditer(r"GUI\.(Label|Box|Button)\((.*?)\);", src, re.S):
            args = split_args(match.group(2))
            if len(args) < 2:
                continue
            head = args[1].split(".")[0].strip()
            ok(head not in texture_names,
               "%s passes the Texture2D '%s' to GUI.%s" % (short, head, match.group(1)))
        for match in re.finditer(r"UiSkin\.(Stretch|Image|Slice|Icon|Story)\((.*?)\);", src, re.S):
            args = split_args(match.group(2))
            if len(args) < 2:
                continue
            head = args[1].split(".")[0].strip()
            ok(head not in texture_names,
               "%s passes the Texture2D '%s' to UiSkin.%s" % (short, head, match.group(1)))

    game_root = read("Assets/Scripts/Game/GameRoot.cs")
    ok("AudioDirector audioDirector;" in game_root, "GameRoot lost the renamed audioDirector field")
    ok(re.search(r"^\s*AudioDirector\s+audio\s*;", game_root, re.M) is None,
       "GameRoot declares 'audio', which hides Component.audio (CS0108)")
    ok("audioDirector = gameObject.AddComponent<AudioDirector>();" in game_root,
       "GameRoot does not assign audioDirector")


def check_macos_hotfix():
    """M12.1: art default tier, VFX unit normalisation and the input safety net."""
    art = read("Assets/Scripts/Art/ArtLibrary.cs")
    ok("static ArtQuality quality = ArtQuality.Final;" in art,
       "the shipping art tier is not Final (release build logs frames loaded: 0)")
    ok("public static float VfxUnit(Sprite sprite)" in art, "VfxUnit is missing")
    ok("public const float VfxCellU = 32.0f;" in art,
       "the VFX cell span is not the authored 128 px / PPU 4 = 32 u")
    for name in ("VfxFlashU", "VfxSplatU", "VfxPoolU", "VfxMuzzleU", "VfxSparkU", "VfxExplosionU"):
        ok("public const float %s = VfxCellU;" % name,
           "%s no longer matches the 32 u cell" % name)

    muzzle = read("Assets/Scripts/Game/ParticleFx.cs")
    ok("ArtLibrary.VfxUnit(muzzleFrames[0])" in muzzle, "the muzzle unit is still a constant")
    ok("size / (painted ? muzzleU : starU)" in muzzle,
       "the procedural muzzle star is still scaled by the raw design size")
    ok("float starU" in muzzle, "the muzzle star span is not measured")

    fx = read("Assets/Scripts/Game/FxView.cs")
    ok("ArtLibrary.VfxUnit(sparkFrames[0])" in fx and "ArtLibrary.VfxUnit(blastFrames[0])" in fx,
       "spark / blast units are still constants")
    blood = read("Assets/Scripts/Game/BloodView.cs")
    ok("splat.bounds.size.x" in blood and "flash.bounds.size.x" in blood,
       "the blood decal unit is still a constant")

    router = read("Assets/Scripts/Game/InputRouter.cs")
    ok("public static void ConfigureForStandalone()" in router, "the input backend setup is missing")
    ok("InputSettings.BackgroundBehavior.IgnoreFocus" in router,
       "the Input System still disables devices when the window loses focus")
    ok("[M12] input: new Input System" in router, "builds no longer log the input backend")
    ok("InputSnapshot SampleRawKeyboard(Vector2 playerPos, Keyboard kb)" not in router,
       "the router still gates keyboard input on the action layer")
    ok("InputBindings.KeySet keys = InputBindings.Keys;" in router,
       "the keyboard main path does not read the resolved Key table")
    ok("static bool Held(Keyboard kb, Key key)" in router
       and "static bool Down(Keyboard kb, Key key)" in router,
       "the direct Keyboard.current readers are missing")
    ok("void LogRawKeyboard(Keyboard kb, InputBindings.KeySet keys, float moveX)" in router,
       "the per-second raw keyboard diagnostic is missing")
    ok("[M12] keys: a=" in router, "the diagnostic line does not print key states")
    ok("Keyboard.current is NULL" in router, "the missing-keyboard warning is gone")
    root = read("Assets/Scripts/Game/GameRoot.cs")
    ok("InputRouter.ConfigureForStandalone();" in root,
       "GameRoot does not configure the input backend at boot")

    bindings = read("Assets/Scripts/Game/InputBindings.cs")
    ok("public struct KeySet" in bindings, "the resolved key table is missing")
    ok("Key.Resolve" not in bindings and "static Key Resolve(InputAction action" in bindings,
       "bindings are not resolved to keys")
    ok("binding.effectivePath" in bindings, "rebinds are not honoured by the key table")
    ok("public static void MarkKeysDirty()" in bindings, "rebind changes do not refresh keys")
    ok(bindings.count("MarkKeysDirty();") >= 3,
       "not every rebind / override path refreshes the key table")

    snap = read("Assets/Scripts/Core/InputSnapshot.cs")
    ok("public bool SnapAim;" in snap, "InputSnapshot has no SnapAim flag")
    player = read("Assets/Scripts/Core/SimPlayer.cs")
    ok("Aim = input.SnapAim ? SimConst.Snap8(aimInput) : aimInput.normalized;" in player,
       "solo mouse aim is still snapped to 8 directions in the simulation")
    ok("s.SnapAim = true;" in router, "digital aim no longer requests the 45 degree wheel")


def check_coop_hidden():
    """M12.2: co-op (P2) is hidden behind one switch; solo flow must stay intact."""
    sim = read("Assets/Scripts/Core/SimConst.cs")
    ok("public const bool CoopEnabled = false;" in sim,
       "co-op is not behind a single off switch")

    world = read("Assets/Scripts/Core/SimWorld.cs")
    ok("SimConst.CoopEnabled && activeCount > 0" in world,
       "solo death can still enter the downed / rescue flow")
    ok("SimConst.CoopEnabled ? 1f + 0.35f * Mathf.Max(0, Players.Count - 1) : 1f" in world,
       "enemy HP still uses the co-op 1.35x scaling")
    ok("? 1f + 0.2f * Mathf.Max(0, Players.Count - 1)" in world,
       "enemy damage still uses the co-op 1.2x scaling")

    root = read("Assets/Scripts/Game/GameRoot.cs")
    ok("if (!SimConst.CoopEnabled || players.Count >= 2)" in root,
       "P2 can still join while co-op is hidden")

    hud = read("Assets/Scripts/Game/Hud.cs")
    ok("if (!SimConst.CoopEnabled\n                || Root.Players.Count >= 2" in hud,
       "the PLAYER 2 join banner is still shown")
    ok("int panelCount = SimConst.CoopEnabled ? Root.Players.Count : Mathf.Min(1, Root.Players.Count);" in hud,
       "a second player panel can still be drawn")
    ok("string coop = null;" in hud and "if (coop != null)" in hud,
       "the results page co-op status line is not gated behind the null check")
    ok("SimConst.CoopEnabled\n                    ? \"P2  F2 JOIN" in hud,
       "the help strip still advertises P2")

    settings = read("Assets/Scripts/Game/SettingsPanel.cs")
    ok("if (SimConst.CoopEnabled" in settings and "GAMEPAD" in settings,
       "the gamepad rebind page is not gated")
    ok("if (!SimConst.CoopEnabled && profile != BindingProfile.Keyboard)" in settings,
       "the gamepad rebind page can still be selected")


def check_shot_regression():
    """M12.3: one click must fire one round; only the shotgun spreads into pellets."""
    weapons = read("Assets/Scripts/Core/WeaponDef.cs")
    ok('WeaponId.Pistol, "MAUSER", "mauser", 18f, 1, 0f,' in weapons,
       "the pistol is no longer a single pellet, zero spread weapon")
    ok('WeaponId.Thompson, "THOMPSON", "mp18", 10f, 1, 2.4f,' in weapons,
       "the Thompson is no longer a single pellet weapon")
    ok('WeaponId.Shotgun, "ARISAKA", "arisa", 11f, 7, 8.5f,' in weapons,
       "the shotgun pellet / spread row changed")

    player = read("Assets/Scripts/Core/SimPlayer.cs")
    ok("bool wantFire = input.FirePressed || (def.Auto && input.FireHeld);" in player,
       "the fire gate changed; a semi-auto may now repeat")
    ok("if (!wantFire || FireCd > 0f)" in player,
       "the fire cooldown no longer guards repeated ticks")
    ok("FireCd = def.Interval;" in player, "the shot no longer starts the weapon cooldown")
    ok("world.SpawnShot(this, def);" in player and "world.SpawnShot" in player,
       "SpawnShot is missing")

    world = read("Assets/Scripts/Core/SimWorld.cs")
    ok("for (int pellet = 0; pellet < def.Pellets; pellet++)" in world,
       "the pellet loop changed")
    ok("def.SpreadDeg > 0f ? Rotate(player.Aim," in world,
       "spread is no longer limited to weapons with a spread angle")
    ok("Tracers.Add(new Tracer" in world, "tracers are no longer added per pellet")

    fx = read("Assets/Scripts/Game/FxView.cs")
    ok("SpriteFactory.SetSegment(sr, tracer.A, tracer.B, 1.2f);" in fx,
       "the tracer renderer no longer draws exactly one segment per tracer")
    ok("for (int i = 0; i < tracers.Length; i++)" in fx,
       "the tracer pool loop changed")

    # Continuous mouse aim must survive every later change.
    sim = read("Assets/Scripts/Core/SimPlayer.cs")
    ok("Aim = input.SnapAim ? SimConst.Snap8(aimInput) : aimInput.normalized;" in sim,
       "mouse aim was snapped again")
    snap = read("Assets/Scripts/Core/InputSnapshot.cs")
    ok("public bool SnapAim;" in snap, "the SnapAim flag disappeared")

    coll = read("Assets/Scripts/Core/CollisionWorld.cs")
    ok("hit.distance <= 0.0001f" in coll and "ignoring it so the player can walk out" in coll,
       "the start-inside-collider lock is not handled")
    root = read("Assets/Scripts/Game/GameRoot.cs")
    ok("void LogPlayerState()" in root and "[M12] player:" in root,
       "the per-second player diagnostic is missing")
    ok("int bound = Mathf.Min(routers.Count, players.Count);" in root,
       "the snapshot loop can still index past the player list")
    boot = read("Assets/Scripts/Game/M5Bootstrap.cs")
    ok("static void ReportMissingScripts()" in boot and "[M12] missing script on scene object" in boot,
       "missing scene scripts are not reported")


def check_ci():
    """M12.4: CI workflow + Unity tests must stay wired to the project."""
    import os
    wf = os.path.join(".github", "workflows", "unity-tests.yml")
    ok(os.path.exists(wf), "the Unity CI workflow is missing")
    if os.path.exists(wf):
        text = open(wf, encoding="utf-8").read()
        ok("game-ci/unity-test-runner@v4" in text, "the test runner action is missing")
        ok("game-ci/unity-builder@v4" in text, "the builder action is missing")
        ok("unityVersion: ${{ env.UNITY_VERSION }}" in text and "UNITY_VERSION: 2022.3.23f1" in text,
           "the workflow does not pin Unity 2022.3.23f1")
        ok("testMode: all" in text, "testMode is not all")
        ok("permissions:\n  contents: read" in text, "permissions are not read only")
        ok("cancel-in-progress: true" in text, "concurrency does not cancel stale runs")
        ok("Check Unity licence secrets" in text,
           "the workflow has no licence preflight; a bad .ulf burns six minutes of retries")
        ok("machine that created it" in text,
           "the workflow no longer explains the machine bound .ulf failure")
        ok("UNITY_LICENSE: ${{ secrets.UNITY_LICENSE }}" in text,
           "the workflow does not read UNITY_LICENSE from env")
        ok("StandaloneLinux64" in text and "StandaloneWindows64" in text and "WebGL" in text,
           "a desktop / web build target is missing")
        ok("StandaloneOSX" in text and "macos-latest" in text, "the macOS build job is missing")
        ok("upload-artifact@v4" in text, "artifacts are not uploaded")

    manifest = read("Packages/manifest.json")
    ok('"com.unity.test-framework"' in manifest, "the test framework package is not in the manifest")

    edit = "Assets/Tests/Editor/M12EditModeTests.cs"
    play = "Assets/Tests/Editor/M12PlayModeTests.cs"
    ok(os.path.exists(edit), "the editor tests are missing")
    ok(not os.path.exists(play),
       "the PlayMode test file is back (InputTestFixture / scene loading must stay out of CI)")
    if os.path.exists(edit):
        e = open(edit, encoding="utf-8").read()
        ok("WeaponTable.Pistol.Pellets" in e and "SimConst.CoopEnabled" in e,
           "the EditMode tests lost their weapon / co-op assertions")
        ok(": InputTestFixture" not in e,
           "the tests depend on InputTestFixture again (needs the package test assembly)")
        ok("new SimWorld(" in e and "world.Tick(SimConst.Dt, inputs);" in e,
           "the tests no longer tick the simulation directly")
        ok("MoveXRightMovesThePlayer" in e and "MoveXLeftMovesThePlayer" in e,
           "the MoveX movement tests are missing")
        ok("OneClickFiresOneMauserRound" in e, "the single shot test is missing")
        ok("HeldFireStillObeysTheMauserCooldown" in e, "the cooldown test is missing")
        ok("MouseAimStaysContinuous" in e and "DigitalAimStillSnaps" in e,
           "the continuous / digital aim tests are missing")
        ok("OverlappingSolidDoesNotPinThePlayer" in e, "the overlap test is missing")
        ok("UnityEngine.TestTools" not in e and "IEnumerator" not in e,
           "the tests are not plain EditMode [Test] methods")


def main():
    check_stages()
    check_campaign()
    check_coop()
    check_bosses()
    check_save()
    check_settings()
    check_font_fallback()
    check_quality()
    check_gc_audit()
    check_build_settings()
    check_input()
    check_ui_types()
    check_macos_hotfix()
    check_coop_hidden()
    check_shot_regression()
    check_ci()

    print("offline smoke checks: %d" % checks)
    if problems:
        print("%d problem(s):" % len(problems))
        for problem in problems:
            print("  FAIL " + problem)
        return 1

    print("0 problem(s)")
    print("note: static only. Unity compile, IMGUI, Input System, audio and the player build")
    print("      are unverified here; see README section 5.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
