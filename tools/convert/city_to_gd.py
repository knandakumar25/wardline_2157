"""Converts a CityBuilder-based C# city file (e.g. RioCity.cs) to its GDScript twin.

Only the regular literal shape those files use is handled: `new XSpec(...)`, `new[] { ... }`,
`new WorldPoint[] { new(x, y), ... }`, `new SeaEdge(SeaSide.X, n)`, `new QuestBranchChoice(...)`,
and the trailing named arguments UnlockAfterMission / SecondOperation / ForCityOperative.
Usage: python city_to_gd.py <CityFile.cs> <out.gd>
"""
import re
import sys


def convert(src: str, name: str) -> str:
    doc = re.search(r"/// <summary>\s*\n((?:\s*///.*\n)+?)\s*/// </summary>\s*\npublic static class", src)
    summary = " ".join(l.strip().lstrip("/").strip() for l in doc.group(1).splitlines()) if doc else name
    consts = re.search(r"private const string (.*?);", src)
    start = src.index("CityBuilder.Build(new CitySpec(") + len("CityBuilder.Build(new CitySpec(")
    end = src.rindex("));")
    body = src[start:end]
    # Named trailing arguments become an options dictionary.
    body = body.replace("ForCityOperative: true)", "null, null, true)")
    keys = [m.start() for m in re.finditer(r"(UnlockAfterMission|SecondOperation): ", body)]
    if keys:
        head, tail = body[:keys[0]], body[keys[0]:]
        tail = tail.replace("UnlockAfterMission: ", '"unlock_after_mission": ').replace("SecondOperation: ", '"second_operation": ')
        body = head + "{" + tail.rstrip() + "}"
    body = re.sub(r"new WorldPoint\[\]\s*\{", "[", body)
    body = re.sub(r"new\[\]\s*\{", "[", body)
    body = body.replace("System.Array.Empty<WorldPoint>()", "[]").replace("Array.Empty<WorldPoint>()", "[]").replace("Array.Empty<SeaEdge>()", "[]")
    # Bare target-typed new(x, y) are WorldPoints inside the river array.
    body = re.sub(r"(?<![\w.])new\((?=\d)", "WorldPoint.new(", body)
    body = re.sub(r"new (DistrictSpec|PersonSpec|QuestSpec|OperationSpec)\(", r"CityBuilder.\1.new(", body)
    body = body.replace("new QuestBranchChoice(", "QuestModels.QuestBranchChoice.new(")
    body = re.sub(r"new SeaEdge\(SeaSide\.(\w+),", lambda m: "WorldModels.SeaEdge.new(WorldModels.SeaSide.%s," % m.group(1).upper(), body)
    body = re.sub(r"QuestShape\.(\w+)", lambda m: "CityBuilder.QuestShape.%s" % m.group(1).upper(), body)
    body = body.replace("CityBuilder.FinalMission", "CityBuilder.final_mission()")
    # Square brackets from original braces: closing braces that belonged to arrays.
    out_chars, in_str, i = [], False, 0
    while i < len(body):
        ch = body[i]
        if ch == '"' and body[i - 1] != "\\":
            in_str = not in_str
        if not in_str and ch == "}" and not body[:i].rstrip().endswith('"unlock_after_mission"'):
            # Dictionary braces were written as { ... } above; only array braces remain as "}".
            pass
        out_chars.append(ch)
        i += 1
    body = "".join(out_chars)
    return summary, consts.group(1) if consts else "", body


def fix_braces(body: str) -> str:
    """Array literals still close with '}'; the options dictionary opened with '{' keeps its own."""
    out, in_str, depth_stack = [], False, []
    for i, ch in enumerate(body):
        if ch == '"' and (i == 0 or body[i - 1] != "\\"):
            in_str = not in_str
        if not in_str and ch == "[":
            depth_stack.append("[")
        elif not in_str and ch == "{":
            depth_stack.append("{")
        elif not in_str and ch == "}":
            top = depth_stack.pop() if depth_stack else "{"
            out.append("]" if top == "[" else "}")
            continue
        elif not in_str and ch == "]":
            depth_stack.pop() if depth_stack else None
        out.append(ch)
    return "".join(out)


def main() -> None:
    path, out_path = sys.argv[1], sys.argv[2]
    src = open(path, encoding="utf-8").read()
    cls = re.search(r"public static class (\w+)", src).group(1)
    summary, consts, body = convert(src, cls)
    body = fix_braces(body)
    snake = re.sub(r"(?<!^)(?=[A-Z])", "_", cls).lower()
    lines = [f"class_name {cls}", "extends RefCounted", "## " + summary.replace("<see cref=\"", "").replace("\" />", ""), "", "static var _definition: WorldDefinition = null", ""]
    for m in re.finditer(r'(\w+) = ("(?:[^"\\]|\\.)*")', consts):
        lines.insert(4, f"const {re.sub(r'(?<!^)(?=[A-Z])', '_', m.group(1)).upper()} := {m.group(2)}")
    lines += ["", "## The city as data, built on first use.", "static func definition() -> WorldDefinition:",
              "\tif _definition == null:", "\t\t_definition = CityBuilder.build(CityBuilder.CitySpec.new(" + body + "))", "\treturn _definition", ""]
    text = "\n".join(lines)
    # Constants referenced by name in the body (Grid, Dockers, ...) -> upper snake, outside string literals only.
    names = [m.group(1) for m in re.finditer(r"(\w+) = \"", consts)]
    parts = re.split(r'("(?:[^"\\]|\\.)*")', text)
    for idx in range(0, len(parts), 2):
        for n in names:
            parts[idx] = re.sub(r"(?<![\w.])%s(?!\w)" % n, re.sub(r"(?<!^)(?=[A-Z])", "_", n).upper(), parts[idx])
    text = "".join(parts)
    open(out_path, "w", encoding="utf-8", newline="\n").write(text)


main()
