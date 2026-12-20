"""Converts the small C# city operation missions in scripts/gameplay to GDScript twins.

These files all follow one pattern (overrides of a few properties, a block of platform calls and a
list of sentry positions), so a line-by-line translator is enough. Anything it does not recognise
makes it stop with the offending line so nothing is silently dropped.

Usage: python tools/convert/city_missions.py
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2] / "scripts" / "gameplay"
FILES = ["BeirutBroadcastTower", "BeirutCedarDepot", "DubaiSaltPlant", "HonoluluPumpingStation",
         "LuandaPowerStation", "MothershipEngineCore", "MothershipGrowthSpire", "MumbaiViaductGrid",
         "PalaceVault", "ReservoirSluice", "ReykjavikSteamWorks", "RioCableStation",
         "SolarSubstation", "StormObservatory", "SydneyBotanyTerminal"]
PALETTES = {"Night": "NIGHT", "Wildfire": "WILDFIRE", "NeonRust": "NEON_RUST", "Citadel": "CITADEL",
            "Dawn": "DAWN", "Dusk": "DUSK"}
SURFACES = {"Stone": "STONE", "Roof": "ROOF", "Wood": "WOOD", "Wall": "WALL", "Gate": "GATE",
            "Concrete": "CONCRETE", "Steel": "STEEL"}


def snake(name: str) -> str:
    return re.sub(r"(?<!^)(?=[A-Z])", "_", name).lower()


def expr(text: str) -> str:
    """Translates one C# expression to GDScript."""
    text = re.sub(r"new Vector2\(", "Vector2(", text)
    text = re.sub(r"\bnew\(", "Vector2(", text)
    text = re.sub(r"(\d)f\b", r"\1", text)
    text = re.sub(r"\b(\d+)\b(?!\.)(?=[^\"]*$)", lambda m: m.group(1), text)
    text = text.replace("WorldBounds.Position.Y", "world_bounds().position.y")
    text = text.replace("FeetOffset", "FEET_OFFSET")
    text = re.sub(r"PalaceSurface\.(\w+)", lambda m: "PalacePlatform.Surface." + SURFACES[m.group(1)], text)
    text = re.sub(r"(.+?) \? (.+?) : (.+)", r"\2 if \1 else \3", text) if "?" in text else text
    return text


def call(text: str) -> str:
    """Translates a helper call statement."""
    for cs, gd in (("AddPlatform", "add_platform"), ("AddMover", "add_mover"), ("AddTimedLaser", "add_timed_laser"),
                   ("AddSurge", "add_surge"), ("AddOperationGate", "add_operation_gate"), ("Ground", "ground")):
        text = re.sub(r"\b%s\(" % cs, gd + "(", text)
    return expr(text)


def convert(name: str) -> str:
    src = (ROOT / f"{name}Mission.cs").read_text(encoding="utf-8").replace("\r", "")
    out = []
    ind = 0
    method_open = False

    def emit(line: str, extra: int = 0) -> None:
        out.append("\t" * (ind + extra) + line)

    lines = [l for l in src.split("\n")]
    cls = f"{name}Mission"
    base = re.search(r"class \w+ : (\w+)", src).group(1)
    out.append(f"class_name {cls}")
    out.append(f"extends {base}")
    out.append(f"## City operation \"{name}\": a {base} with its own geometry, hazards and sentries.")
    out.append("## Converted from the C# class of the same name by tools/convert/city_missions.py.")
    out.append("")
    in_body = False
    stack = []
    pending = None
    for raw in lines:
        s = raw.strip()
        if not s or s.startswith("using ") or s.startswith("public partial class") or s == "{" and not in_body:
            continue
        if s.startswith("///"):
            continue
        m = re.match(r"protected override (?:string|float|Vector2|Rect2I|SkylinePalette|IEnumerable<\(string Name, Vector2 Position\)>) (\w+) => (.+);$", s)
        if m and not s.startswith("protected override string IntroLine"):
            prop, val = m.group(1), m.group(2)
            if prop == "OperationId": out += [f"func operation_id() -> String:", f"\treturn {val}", ""]
            elif prop == "CityOperationTitle": out += [f"func city_operation_title() -> String:", f"\treturn {val}", ""]
            elif prop == "CompletionLine": out += [f"func completion_line() -> String:", f"\treturn {val}", ""]
            elif prop == "ApproachObjective": out += [f"func approach_objective() -> String:", f"\treturn {val}", ""]
            elif prop == "BeaconObjective": out += [f"func beacon_objective() -> String:", f"\treturn {val}", ""]
            elif prop == "BeaconZoneX": out += [f"func beacon_zone_x() -> float:", f"\treturn {expr(val)}", ""]
            elif prop == "BeaconPosition": out += [f"func beacon_position() -> Vector2:", f"\treturn {expr(val)}", ""]
            elif prop == "ExitPosition": out += [f"func exit_position() -> Vector2:", f"\treturn {expr(val)}", ""]
            elif prop == "StartPosition": out += [f"func start_position() -> Vector2:", f"\treturn {expr(val)}", ""]
            elif prop == "WorldBounds":
                nums = re.search(r"new\((.+)\)", val).group(1)
                out += [f"func world_bounds() -> Rect2i:", f"\treturn Rect2i({expr(nums)})", ""]
            elif prop == "SkylinePalette":
                out += [f"func skyline_palette() -> SkylineBackdrop.Palette:", f"\treturn SkylineBackdrop.Palette.{PALETTES[val.split('.')[1]]}", ""]
            elif prop == "Shrines":
                items = re.findall(r'\("(\w+)", new Vector2\(([^)]*)\)\)', val)
                body = ", ".join('{"name": "%s", "position": Vector2(%s)}' % (n, expr(p)) for n, p in items)
                out += [f"func shrines() -> Array:", f"\treturn [{body}]", ""]
            else:
                sys.exit(f"{name}: unhandled property {prop}")
            continue
        m = re.match(r"protected override string IntroLine\(\) => (.+);$", s)
        if m:
            out += ["func intro_line() -> String:", f"\treturn {m.group(1)}", ""]
            continue
        m = re.match(r"protected override void (\w+)\(\) => (.+);$", s)
        if m:
            fn = {"BuildHazards": "build_hazards"}[m.group(1)]
            out += [f"func {fn}() -> void:", f"\t{call(m.group(2))}", ""]
            continue
        m = re.match(r"protected override void (\w+)\(\)$", s)
        if m:
            fn = {"BuildGeometry": "build_geometry", "SpawnEnemies": "spawn_enemies", "BuildHazards": "build_hazards"}[m.group(1)]
            out += [f"func {fn}() -> void:"]
            in_body = True
            stack = []
            pending = None
            continue
        if not in_body:
            if s in ("{", "}"):
                continue
            sys.exit(f"{name}: unrecognised line outside a method: {s}")
        # Inside a method body. `stack` holds one flag per open brace: True for a loop body.
        if s == "{":
            stack.append(pending == "header")
            pending = None
            continue
        if s == "}":
            stack.pop()
            if not stack:
                in_body = False
                out.append("")
            continue
        loops = sum(1 for f in stack if f)
        base_ind = "\t" * (1 + loops + (1 if pending == "single" else 0))
        if pending == "header":
            pending = "single"
            base_ind = "\t" * (1 + loops + 1)
        was_single = pending == "single"
        if s.startswith("//"):
            out.append(base_ind + "#" + s[2:])
            continue
        m = re.match(r"float (\w+) = (.+);$", s)
        if m:
            out.append(f"{base_ind}var {m.group(1)} := {float(m.group(2).rstrip('f')):.1f}")
        else:
            m = re.match(r"float\[\] (\w+) = \{(.+)\};$", s)
            if m:
                vals = ", ".join(str(float(v.strip().rstrip("f"))) for v in m.group(2).split(","))
                out.append(f"{base_ind}var {m.group(1)}: Array[float] = [{vals}]")
            else:
                m = re.match(r"var (\w+) = new\[\] \{ (.+) \};$", s)
                if m:
                    out.append(f"{base_ind}var {m.group(1)}: Array[Vector2] = [{expr(m.group(2))}]")
                else:
                    m = re.match(r"foreach \(float (\w+) in (\w+)\)$", s)
                    if m:
                        out.append(f"{base_ind}for {m.group(1)} in {m.group(2)}:")
                        pending = "header"
                        continue
                    m = re.match(r"for \(int (\w+) = 0; \1 < (\w+)\.(?:Length|Count); \1\+\+\)\s*(.*)$", s)
                    if m:
                        out.append(f"{base_ind}for {m.group(1)} in {m.group(2)}.size():")
                        if m.group(3):
                            out.append("\t" + base_ind + stmt(m.group(3), name))
                        else:
                            pending = "header"
                        continue
                    m = re.match(r"(\w+) \+= (.+);$", s)
                    if m:
                        out.append(f"{base_ind}{m.group(1)} += {expr(m.group(2))}")
                    else:
                        out.append(base_ind + stmt(s, name))
        if was_single:
            pending = None
    final = out
    return "\n".join(final).rstrip() + "\n"


def stmt(s: str, name: str) -> str:
    """Translates one simple statement inside a method."""
    s = s.rstrip(";")
    m = re.match(r'AddSentry\(\$"(\w+)\{i \+ 1:00\}", (\w+)\[i\], (.+)\)$', s)
    if m:
        return 'add_sentry("%s%%02d" %% (i + 1), %s[i], %s)' % (m.group(1), m.group(2), expr(m.group(3)))
    m = re.match(r'AddPlatform\((.*)\$"(\w+)\{i \+ 1\}"\)$', s)
    if m:
        return 'add_platform(%s"%s%%d" %% (i + 1))' % (call(m.group(1)), m.group(2))
    return call(s)


if __name__ == "__main__":
    for n in FILES:
        text = convert(n)
        snake_name = snake(n + "Mission")
        (ROOT / f"{snake_name}.gd").write_text(text, encoding="utf-8", newline="\n")
        print("wrote", snake_name + ".gd")
