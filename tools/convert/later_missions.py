"""Converts the boss-finale "later" campaign missions (Foundry Forge shape) from C# to GDScript.

The missions share one template: six sectors, wall columns, one-way catwalks, four ability gates,
vents, one laser grid, a terminal and exit trigger, finite encounters with three manual boss waves,
a three-phase boss and two switch tables. This script pulls each mission's data out of the C# with
regular expressions and renders it into one GDScript template. It exits with an error naming the
missing piece when a file does not fit, so nothing is silently dropped.

Usage: python tools/convert/later_missions.py <CSharpFile.cs> [<CSharpFile.cs> ...]
Writes scripts/gameplay/<snake>.gd beside each .cs file.
"""
import re
import sys
from pathlib import Path

SURFACE = {"Wall": "WALL", "Concrete": "CONCRETE", "Steel": "STEEL", "Gate": "GATE", "Stone": "STONE",
           "Roof": "ROOF", "Wood": "WOOD"}
GATE = {"FireVent": "FIRE_VENT", "RubbleWall": "RUBBLE_WALL", "SonicLock": "SONIC_LOCK", "HeatVent": "HEAT_VENT"}
PALETTE = {"Night": "NIGHT", "Wildfire": "WILDFIRE", "NeonRust": "NEON_RUST", "Citadel": "CITADEL", "Dawn": "DAWN", "Dusk": "DUSK"}


def fail(file, what):
    """Stops with a clear message naming the file and the missing piece."""
    sys.exit(f"{file}: cannot find {what}")


def num(text):
    """A C# numeric literal as GDScript text (drops the f suffix)."""
    return text.strip().rstrip("fF")


def snake(name):
    """CamelCase to snake_case."""
    return re.sub(r"(?<!^)(?=[A-Z])", "_", name).lower()


def grab(src, pattern, file, what, flags=re.S):
    """First regex group of pattern, or a fatal error."""
    m = re.search(pattern, src, flags)
    if not m:
        fail(file, what)
    return m


def block(src, start_pattern, file, what):
    """The text from a method/property header to its matching closing brace or semicolon."""
    m = re.search(start_pattern, src)
    if not m:
        fail(file, what)
    i = src.index("{", m.end() - 1) if "{" in src[m.start():m.end()] else m.end()
    depth, j = 0, src.index("{", m.start())
    for k in range(j, len(src)):
        if src[k] == "{":
            depth += 1
        elif src[k] == "}":
            depth -= 1
            if depth == 0:
                return src[j:k + 1]
    fail(file, what)


def vec(text):
    """'new Vector2(a, b)' as 'Vector2(a, b)'."""
    return re.sub(r"new Vector2\(([^)]*)\)", lambda m: "Vector2(" + num_list(m.group(1)) + ")", text)


def num_list(text):
    """Strips f suffixes from a comma separated list."""
    return ", ".join(num(p) for p in text.split(","))


def convert(path):
    """Converts one mission file."""
    src = path.read_text(encoding="utf-8-sig").replace("\r", "")
    f = path.name
    cls = grab(src, r"public partial class (\w+) : LaterCodeLevel", f, "class")[1] if False else grab(src, r"public partial class (\w+) : LaterCodeLevel", f, "class").group(1)
    prog = grab(src, r"public (\w+) Progress \{ get; \} = new\(\)", f, "progress type").group(1)
    number = grab(src, r"MissionNumber => (\d+)", f, "mission number").group(1)
    bounds = grab(src, r"WorldBounds => new\(([^)]*)\)", f, "world bounds").group(1)
    start = grab(src, r"StartPosition => new\(([^)]*)\)", f, "start position").group(1)
    palette = re.search(r"SkylinePalette => SkylinePalette\.(\w+)", src)
    tint = grab(src, r"PlatformTint => new\(([^)]*)\)", f, "tint").group(1)
    music = grab(src, r'MusicPath => "([^"]+)"', f, "music path").group(1)
    texts = {}
    for key in ("TitleCardTitle", "TitleCardObjective", "IntroLine"):
        if key == "TitleCardObjective" and "TitleCardObjective" not in src:
            continue  # optional override
        # Either WildfireText.Get("KEY", "text") or a plain string literal (key is then None).
        m = grab(src, key + r'\([^)]*\)\s*=>\s*(?:WildfireText\.Get\("([^"]+)",\s*)?"([^"]*)"', f, key)
        texts[key] = (m.group(1), m.group(2))
    completion = grab(src, r'CompletionLine =>\s*"([^"]*)"', f, "completion line").group(1)
    shr = block(src, r"IEnumerable<\(string Name, Vector2 Position\)> Shrines", f, "shrines")
    shrines = re.findall(r'\("(\w+)",\s*new Vector2\((\d+),\s*(\d+)\)\)', shr)
    frag = block(src, r"IEnumerable<Vector2> FragmentPositions", f, "fragment positions")
    frags = re.findall(r"new Vector2\(([^)]*)\)", frag)
    fl = block(src, r"string FragmentLog\(int found\)", f, "fragment log")
    flkey = grab(fl, r'WildfireText\.Get\("(\w+_FRAGMENT_)"', f, "fragment key prefix").group(1)
    fltexts = re.findall(r'\d => "([^"]*)"|_ => "([^"]*)"', fl)
    fltexts = [a or b for a, b in fltexts]
    if len(fltexts) != 3:
        fail(f, "three fragment texts")
    geom = block(src, r"override void BuildGeometry\(\)", f, "BuildGeometry")
    objs = block(src, r"override void BuildObjectives\(\)", f, "BuildObjectives")
    spawn = block(src, r"override void SpawnEnemies\(\)", f, "SpawnEnemies")
    upd = block(src, r"override void UpdateMission\(\)", f, "UpdateMission")
    commit = block(src, r"public bool CommitObjective\(string id\)", f, "CommitObjective")
    checkpoint = block(src, r"override bool CanActivateCheckpoint", f, "CanActivateCheckpoint")
    comp = block(src, r"override string ComputeObjective\(\)", f, "ComputeObjective")
    recovery = block(src, r"override void OnRecoveryStarting\(\)", f, "OnRecoveryStarting")

    # --- geometry ---
    g = []
    for line in geom.split("\n"):
        line = line.strip()
        if line.startswith("AddPlatform(wx"):
            continue  # emitted by the wall-column loop header above
        m = re.match(r"AddPlatform\((.*)\);", line)
        if m:
            parts = [p.strip() for p in m.group(1).split(",")]
            parts[4] = "PalacePlatform.Surface." + SURFACE[parts[4].split(".")[1]]
            g.append("\tadd_platform(" + ", ".join(num(p) if i < 4 else p for i, p in enumerate(parts)) + ")")
            continue
        m = re.match(r'AddObjectiveGate\("(\w+)", GateKind\.(\w+), new Vector2\(([^)]*)\), "([^"]+)"\);', line)
        if m:
            g.append(f'\tadd_objective_gate("{m.group(1)}", AbilityGate.Kind.{GATE[m.group(2)]}, Vector2({num_list(m.group(3))}), "{m.group(4)}")')
            continue
        m = re.match(r'foreach \(float wx in new\[\] \{ ([^}]*) \}\)', line)
        if m:
            xs = ", ".join(num(x) if "." in num(x) else num(x) + ".0" for x in m.group(1).split(","))
            g.append(f"\tfor wx in [{xs}]:")
            g.append("\t\tadd_platform(wx, 260, 24, 180, PalacePlatform.Surface.WALL, false)")
            continue
        if line in ("{", "}") or line.startswith("//") or not line or line.startswith("protected override") \
                or line.startswith("AddPlatform(wx"):
            continue
        fail(f, "known BuildGeometry line: " + line)
    # --- objectives ---
    vents = re.findall(r'new CoolantVent\s*\{\s*Name = "(\w+)",\s*Position = new Vector2\(([^)]*)\),\s*StartOffset = ([\d.]+)f?', objs)
    laser = grab(objs, r'new CyberLaserGrid2D\s*\{(.*?)\};', f, "laser").group(1)
    lname = grab(laser, r'Name = "(\w+)"', f, "laser name").group(1)
    lpos = grab(laser, r"Position = new Vector2\(([^)]*)\)", f, "laser position").group(1)
    lact = grab(laser, r"ActiveDuration = ([\d.]+)f?", f, "laser active").group(1)
    linact = grab(laser, r"InactiveDuration = ([\d.]+)f?", f, "laser inactive").group(1)
    ldmg = grab(laser, r"Damage = ([\d.]+)f?", f, "laser damage").group(1)
    lphase = grab(objs, r'TrackPhaseBoundary\(\w+, "(\w+)"\)', f, "phase id").group(1)
    term = re.search(r"(_\w+) = new PalaceObjective\s*\{\s*Name = \"(\w+)\",\s*Kind = \"Memory\",\s*Position = new Vector2\(([^)]*)\)", objs)
    exitm = grab(objs, r"_exitTrigger = new PalaceObjective\s*\{\s*Name = \"(\w+)\",\s*Kind = \"Exit\",\s*Position = new Vector2\(([^)]*)\)", f, "exit trigger")
    sec = grab(objs, r"string\[\] sectors = \{(.*?)\};", f, "sector labels").group(1)
    sectors = re.findall(r'"([^"]*)"', sec)
    secxs = grab(objs, r"float\[\] sectorXs = \{([^}]*)\}", f, "sector xs").group(1)
    secy = grab(objs, r"Position = new Vector2\(sectorXs\[s\], (\d+)\)", f, "sector y").group(1)
    seccol = grab(objs, r"Modulate = new Color\(([^)]*)\)", f, "sector colour").group(1)
    # --- encounters ---
    encs = re.findall(r'AddEncounter\("(\w+)", new Rect2\(([^)]*)\), new\[\] \{(.*?)\}\);', spawn)
    manual = re.search(r'ManualActivation = new\[\] \{([^}]*)\}\.Contains\(id\)', src)
    manual_ids = re.findall(r'"(\w+)"', manual.group(1))
    # --- commit / update ---
    unlock = grab(commit, r'if \(id == "([^"]+)"\)', f, "exit unlock id").group(1)
    arena = grab(upd, r"X >= (\d+)f && Player\.GlobalPosition\.X <= (\d+)f", f, "arena range")
    milestones = re.findall(r'if \(!Progress\.Has\("([^"]+)"\) && Progress\.CanComplete\("[^"]+"\)( && HasActionEvidence\("[^"]+"\))?\)', upd)
    boss_x = grab(upd, r"Player\.GlobalPosition\.X >= (\d+)f", f, "boss trigger x")
    boss_x = re.findall(r"Player\.GlobalPosition\.X >= (\d+)f", upd)[-1]
    needs_prior = re.search(r"Progress\.Has\(\"(\w+)\"\)\s*\)\s*\{?\s*Spawn", upd)  # optional gating
    gate_prior = re.search(r"X >= \d+f && Progress\.Has\(\"(\w+)\"\)", upd)
    exit_dist = grab(upd, r"DistanceTo\(_exitTrigger\.GlobalPosition\) (<=|<) (\d+)f", f, "exit distance")
    term_dist = re.search(r"DistanceTo\(_\w+Terminal\.GlobalPosition\) < (\d+)f", upd)
    boss_cls = grab(src, r"private (\w+)\? _boss", f, "boss class").group(1)
    boss_m = grab(src, r"_boss = new \w+\s*\{\s*Name = \"(\w+)\",\s*(Global)?Position = new Vector2\(([^)]*)\)", f, "boss spawn")
    boss_prefix = grab(src, r'CanComplete\("(\w+_phase):" \+ stage\)', f, "boss phase prefix").group(1) if "_phase:" in src else None
    boss_prefix = grab(src, r'PhaseAcceptance = stage => Progress\.CanComplete\("([\w]+):" \+ stage\)', f, "boss phase prefix").group(1)
    cps = re.findall(r'"(\w+)" => (true|Progress\.Has\("([^"]+)"\))', checkpoint)
    objsw = re.findall(r'"([^"]+)" => "([^"]*)"', comp)
    hud = "BindCampaignBoss" in src
    if not hud:
        fail(f, "BindCampaignBoss")
    spawn_name = grab(upd, r"(Spawn\w*)\(\);", f, "spawn call").group(1)

    out = []
    w = out.append
    sn = snake(cls)
    w(f"class_name {cls}\nextends LaterCodeLevel\n## Mission {number} (generated by tools/convert/later_missions.py from {f}).\n"
      "## A six-sector boss-finale mission: ability gates, vents, a laser grid, finite encounters with\n"
      "## three manual boss waves, a three-phase boss and an extraction trigger. Also the duck-typed\n"
      "## combat host of its encounters.\n")
    w(f"## The mission's ledger.\nvar progress := {prog}.new()\n## Distance beyond which a remote encounter retires.\nvar encounter_retirement_distance := 1600.0\n")
    w("var _encounters: Array[WildfireEncounter] = []\nvar _vents: Array[CoolantVent] = []\nvar _lasers: Array[CyberLaserGrid2D] = []")
    w("## Saved process modes during recovery: array of {\"node\": Node, \"mode\": int}.\nvar _recovery_modes: Array = []")
    if term:
        w("var _terminal: PalaceObjective")
    w(f"var _exit_trigger: PalaceObjective\nvar _dialogue: CyberDialogueBubble\nvar _accepted_sound: AudioStreamPlayer\nvar _boss: {boss_cls}\n"
      "var _milestone_rewards := {}\nvar _recovering_local := false\nvar _boss_spawned := false\n")
    w("## The combat host's player.\nvar combat_player: CyberShogun:\n\tget:\n\t\treturn player\n")
    w("## True while combat and hazards must hold still.\nvar gameplay_suspended: bool:\n\tget:\n\t\treturn _recovering_local or mission_complete or not is_inside_tree() or get_tree().paused\n\n")
    w("func ledger() -> LaterMissionProgress:\n\treturn progress\n\n\nfunc can_extract() -> bool:\n\treturn progress.can_extract()\n\n")
    w(f"func mission_number() -> int:\n\treturn {number}\n\n\nfunc world_bounds() -> Rect2i:\n\treturn Rect2i({num_list(bounds)})\n\n")
    w(f"func start_position() -> Vector2:\n\treturn Vector2({num_list(start)})\n\n")
    if palette:
        w(f"func skyline_palette() -> SkylineBackdrop.Palette:\n\treturn SkylineBackdrop.Palette.{PALETTE[palette.group(1)]}\n\n")
    w(f"func platform_tint() -> Color:\n\treturn Color({num_list(tint)})\n\n")
    w(f'func music_path() -> String:\n\treturn "{music}"\n\n')
    def esc(s): return s.replace('"', '\\"')

    def textexpr(pair):
        """GDScript expression for a (key, text) pair; plain literal when the C# had no key."""
        return f'WildfireText.get_text("{pair[0]}", "{esc(pair[1])}")' if pair[0] else f'"{esc(pair[1])}"'

    w(f'func title_card_title(_narrative_title: String) -> String:\n\treturn {textexpr(texts["TitleCardTitle"])}\n\n')
    if "TitleCardObjective" in texts:
        w(f'func title_card_objective(_narrative_objective: String) -> String:\n\treturn {textexpr(texts["TitleCardObjective"])}\n\n')
    w(f'func intro_line() -> String:\n\treturn {textexpr(texts["IntroLine"])}\n\n')
    w(f'func completion_line() -> String:\n\treturn "{esc(completion)}"\n\n')
    w("func shrines() -> Array:\n\treturn [" + ",\n\t\t".join(f'{{"name": "{n}", "position": Vector2({x}, {y})}}' for n, x, y in shrines) + "]\n\n")
    w("func fragment_positions() -> Array[Vector2]:\n\treturn [" + ", ".join(f"Vector2({num_list(p)})" for p in frags) + "]\n\n")
    w("func fragment_log(found: int) -> String:\n\tvar text := \"" + esc(fltexts[2]) + "\"\n\tif found == 1:\n\t\ttext = \"" + esc(fltexts[0]) +
      "\"\n\telif found == 2:\n\t\ttext = \"" + esc(fltexts[1]) + f"\"\n\treturn WildfireText.get_text(\"{flkey}%d\" % found, text)\n\n")
    w("func build_geometry() -> void:\n" + "\n".join(g) + "\n\n")
    w("func build_objectives() -> void:")
    for n, p, off in vents:
        w(f'\tvar vent_{n.lower()} := CoolantVent.new()\n\tvent_{n.lower()}.name = "{n}"\n\tvent_{n.lower()}.position = Vector2({num_list(p)})\n'
          f'\tvent_{n.lower()}.start_offset = {off}\n\tactors.add_child(vent_{n.lower()})\n\t_vents.append(vent_{n.lower()})')
    w(f'\tvar laser := CyberLaserGrid2D.new()\n\tlaser.name = "{lname}"\n\tlaser.position = Vector2({num_list(lpos)})\n\tlaser.beam_length = 240.0\n'
      f'\tlaser.direction = Vector2.DOWN\n\tlaser.active_duration = {lact}\n\tlaser.inactive_duration = {linact}\n\tlaser.damage = {ldmg}\n'
      f'\ttrack_phase_boundary(laser, "{lphase}")\n\tactors.add_child(laser)\n\t_lasers.append(laser)')
    if term:
        w(f'\t_terminal = PalaceObjective.new()\n\t_terminal.name = "{term.group(2)}"\n\t_terminal.kind = "Memory"\n\t_terminal.position = Vector2({num_list(term.group(3))})\n\tactors.add_child(_terminal)')
    w(f'\t_exit_trigger = PalaceObjective.new()\n\t_exit_trigger.name = "{exitm.group(1)}"\n\t_exit_trigger.kind = "Exit"\n\t_exit_trigger.position = Vector2({num_list(exitm.group(2))})\n\tactors.add_child(_exit_trigger)')
    w("\tvar sectors := [" + ", ".join(f'"{esc(s)}"' for s in sectors) + "]")
    w("\tvar sector_xs := [" + ", ".join(num(x) if "." in num(x) else num(x) + ".0" for x in secxs.split(",")) + "]")
    w(f"\tfor s in sectors.size():\n\t\tvar label := Label.new()\n\t\tlabel.text = sectors[s]\n\t\tlabel.position = Vector2(sector_xs[s], {secy})\n"
      f"\t\tlabel.modulate = Color({num_list(seccol)})\n\t\tlabel.add_theme_font_size_override(\"font_size\", 14)\n\t\tworld.add_child(label)")
    w('\t_dialogue = CyberDialogueBubble.new()\n\t_dialogue.name = "MissionDialogue"\n\tadd_child(_dialogue)\n\t_accepted_sound = AudioStreamPlayer.new()\n'
      '\t_accepted_sound.name = "AcceptedSound"\n\t_accepted_sound.bus = "SFX"\n\t_accepted_sound.volume_db = -4.0\n\tadd_child(_accepted_sound)\n'
      '\tif ResourceLoader.exists("res://assets/sound/parry.wav"):\n\t\t_accepted_sound.stream = load("res://assets/sound/parry.wav")\n\n')
    w("func spawn_enemies() -> void:\n\tvar T := true\n\tvar F := false\n\tfor e in [")
    rows = []
    for eid, rect, members in encs:
        a = [p.strip() for p in rect.split(",")]
        ms = re.findall(r"\(new Vector2\((\d+), (\d+)\), (true|false)\)", members)
        if len(set(y for _, y, _ in ms)) != 1 or ms[0][1] != "554":
            fail(f, "member y 554 in " + eid)
        rows.append(f'["{eid}", {num(a[0])}, {num(a[2])}, [' + ", ".join(f"[{x}, {'T' if g == 'true' else 'F'}]" for x, _, g in ms) + "]]")
        if num(a[1]) != "200" or num(a[3]) != "500":
            fail(f, "activation y/height in " + eid)
    w("\t\t" + ",\n\t\t".join(rows) + "]:")
    w("\t\tvar members: Array = []\n\t\tfor m: Array in e[3]:\n\t\t\tmembers.append({\"position\": Vector2(m[0], 554), \"gunner\": m[1]})\n\t\t_add_encounter(e[0], Rect2(e[1], 200, e[2], 500), members)\n\n")
    ml = "[" + ", ".join(f'"{i}"' for i in manual_ids) + "]"
    w("func _add_encounter(id: String, activation: Rect2, members: Array) -> void:\n\tvar encounter := WildfireEncounter.new()\n\tencounter.name = \"Encounter_\" + id\n"
      f"\tencounter.id = id\n\tencounter.activation = activation\n\tencounter.members = members\n\tencounter.mission = self\n\tencounter.manual_activation = id in {ml}\n"
      "\tencounter.acceptance = func() -> bool: return progress.can_start_formation(id)\n\tactors.add_child(encounter)\n\t_encounters.append(encounter)\n\n")
    w("## Commits a ledger event when allowed; pays one point per milestone and refreshes the objective.\n"
      "func commit_objective(id: String) -> bool:\n\tif gameplay_suspended or not progress.can_complete(id):\n\t\treturn false\n\tvar completed := progress.complete(id)\n"
      "\tif completed:\n\t\tif _accepted_sound != null and is_inside_tree() and _accepted_sound.stream != null:\n\t\t\t_accepted_sound.play()\n"
      "\t\tif not _milestone_rewards.has(id):\n\t\t\t_milestone_rewards[id] = true\n\t\t\tscore.add_point()\n\t\tcurrent_objective = compute_objective()\n"
      f'\t\tif id == "{unlock}":\n\t\t\t_exit_trigger.visible = true\n\treturn completed\n\n')
    plain = [m for m, e in milestones if not e]
    action = [m for m, e in milestones if e]
    w("func update_mission() -> void:\n\tsuper.update_mission()\n\tif gameplay_suspended or player == null:\n\t\treturn\n"
      f"\tif player.global_position.x >= {arena.group(1)}.0 and player.global_position.x <= {arena.group(2)}.0:\n\t\tfor encounter in _encounters:\n"
      "\t\t\tif encounter.manual_activation:\n\t\t\t\tencounter.activate()")
    # keep ledger order: one loop per kind preserves relative order within kind, order across kinds is irrelevant
    w("\tfor id in [" + ", ".join(f'"{i}"' for i in plain) + "]:\n\t\tif not progress.has(id) and progress.can_complete(id):\n\t\t\tcommit_objective(id)")
    w("\tfor id in [" + ", ".join(f'"{i}"' for i in action) + "]:\n\t\tif not progress.has(id) and progress.can_complete(id) and has_action_evidence(id):\n\t\t\tcommit_objective(id)")
    final = f'progress.has("{boss_prefix}:3")'
    prior = f' and progress.has("{gate_prior.group(1)}")' if gate_prior else ""
    w(f"\tif not _boss_spawned and not {final} and player.global_position.x >= {boss_x}.0{prior}:\n\t\t{snake(spawn_name)}()")
    if term and term_dist:
        w(f"\tif _terminal != null and not _terminal.collected and {final} \\\n\t\t\tand player.global_position.distance_to(_terminal.global_position) < {term_dist.group(1)}.0:\n\t\t_terminal.set_collected()")
        w(f"\tif _exit_trigger != null and progress.can_extract() and _terminal.collected \\\n\t\t\tand player.global_position.distance_to(_exit_trigger.global_position) {exit_dist.group(1)} {exit_dist.group(2)}.0:\n\t\tcomplete_mission()\n\n")
    else:
        w(f'\tif not progress.has("extract") and can_extract() and _exit_trigger != null \\\n\t\t\tand player.global_position.distance_to(_exit_trigger.global_position) {exit_dist.group(1)} {exit_dist.group(2)}.0:\n\t\tcommit_objective("extract")\n\t\tcomplete_mission()\n\n')
    bpos = vec("new Vector2(" + boss_m.group(3) + ")")[4:] if False else "Vector2(" + num_list(boss_m.group(3)) + ")"
    w(f"## Spawns the boss; each phase change commits the matching ledger stage.\nfunc {snake(spawn_name)}() -> void:\n\t_boss_spawned = true\n\t_boss = {boss_cls}.new()\n"
      f'\t_boss.name = "{boss_m.group(1)}"\n\t_boss.position = {bpos}\n'
      "\t_boss.boss_health_changed.connect(func(_current: float, _max_value: float, phase: int) -> void:\n"
      f'\t\tif phase == 2 and not progress.has("{boss_prefix}:1") and progress.can_complete("{boss_prefix}:1"):\n\t\t\tcommit_objective("{boss_prefix}:1")\n'
      f'\t\telif phase == 3 and not progress.has("{boss_prefix}:2") and progress.can_complete("{boss_prefix}:2"):\n\t\t\tcommit_objective("{boss_prefix}:2"))\n'
      f'\t_boss.boss_defeated.connect(func() -> void:\n\t\tif not progress.has("{boss_prefix}:3") and progress.can_complete("{boss_prefix}:3"):\n\t\t\tcommit_objective("{boss_prefix}:3"))\n'
      f'\t_boss.target = player\n\t_boss.phase_acceptance = func(stage: int) -> bool: return progress.can_complete("{boss_prefix}:%d" % stage)\n'
      '\tactors.add_child(_boss)\n\t(get_node("CyberCombatHud") as CyberCombatHud).bind_campaign_boss(_boss)\n\n')
    w("func can_activate_checkpoint(shrine: PalaceObjective) -> bool:\n\tif gameplay_suspended:\n\t\treturn false\n\tmatch str(shrine.name):")
    for n, cond, need in cps:
        w(f'\t\t"{n}": return ' + ("true" if cond == "true" else f'progress.has("{need}")'))
    w("\treturn false\n\n")
    w("func compute_objective() -> String:\n\tmatch progress.current():")
    for k, v in objsw:
        w(f'\t\t"{k}": return "{esc(v)}"')
    w('\treturn "Mission complete"\n\n')
    pref_formations = "[" + ", ".join(f'"{i}"' for i in manual_ids) + "]"
    w("func has_combat_event(id: String) -> bool:\n\treturn progress.has(id)\n\n\n## Records a finished encounter; refused while recovering or paused.\n"
      "func try_complete_combat_event(id: String) -> bool:\n\treturn not gameplay_suspended and progress.complete(id)\n\n\n"
      "## At most six enemies live at once.\nfunc can_activate_encounter(members: int) -> bool:\n\tif gameplay_suspended:\n\t\treturn false\n"
      "\tvar living := 0\n\tfor e in _encounters:\n\t\tliving += e.living_members()\n\treturn living + members <= 6\n\n\n"
      "func reward_member(id: String) -> void:\n\tif progress.reward(id):\n\t\tscore.add_point()\n\n\n"
      "func launch_round(origin: Vector2, heading: Vector2, source: WildfireGunner) -> void:\n\tif gameplay_suspended or heading.length_squared() <= 0.0:\n\t\treturn\n"
      "\tvar round_node := WildfireRound.new()\n\tround_node.heading = heading\n\tround_node.source = source\n\tactors.add_child(round_node)\n\tround_node.global_position = origin\n\n\n"
      "func on_recovery_starting() -> void:\n\t_recovering_local = true\n\tclear_transient_combat()\n\tif _accepted_sound != null:\n\t\t_accepted_sound.stop()\n"
      "\t# Frees an unfinished boss and rearms its waves; the caller clears its own references.\n"
      f'\tif reset_arena_attempt(_boss, "{boss_prefix}", {pref_formations}):\n\t\t_boss = null\n\t\t_boss_spawned = false\n'
      "\tfor e in _encounters:\n\t\te.reset_incomplete()\n\tfor n in actors.find_children(\"*\", \"\", true, false):\n\t\tif n.is_queued_for_deletion():\n\t\t\tcontinue\n"
      "\t\t_recovery_modes.append({\"node\": n, \"mode\": n.process_mode})\n\t\tn.process_mode = Node.PROCESS_MODE_DISABLED\n\n\n"
      "func on_recovery_completed() -> void:\n\tfor state: Dictionary in _recovery_modes:\n\t\tif is_instance_valid(state[\"node\"]) and not state[\"node\"].is_queued_for_deletion():\n"
      "\t\t\tstate[\"node\"].process_mode = state[\"mode\"]\n\t_recovery_modes.clear()\n\t_recovering_local = false\n")
    target = path.with_name(snake(path.stem) + ".gd")
    target.write_text("\n".join(out).replace("\n\n\n\n", "\n\n\n"), encoding="utf-8", newline="\n")
    print("wrote", target)


if __name__ == "__main__":
    for arg in sys.argv[1:]:
        convert(Path(arg))
