"""Translates one NUnit test file into a GdUnit4 suite, on top of cs2gd.py.

Usage: python tools/convert/nunit2gd.py tests/AxiomForce.Tests/OperativeRosterTests.cs [more files]
Writes tests/ported/test_<snake>.gd (the "Tests" suffix is dropped). Run it while the C# game scripts still exist,
because cs2gd reads them to learn class and member names.

What it does, in plain terms:
  1. Rewrites every `Assert.That(actual, <constraint>[, message])` into a call of one of the `nu_*` helpers in
     tests/support/nunit_suite.gd, which the suite extends.
  2. Drops the NUnit attributes after remembering them: `[Test]`/`[TestCase]`/`[TestCaseSource]` methods are
     renamed `Test_<Name>`, `[SetUp]` becomes `before_test`, `[TearDown]` becomes `after_test`.
  3. Lets cs2gd translate the rest (it is ordinary C#), then puts each method's `[TestCase]` arguments back
     as a GdUnit4 `test_parameters` default value.
It is a starting point: the output is compiled and run, and what the translator cannot express is fixed by hand.
"""
from __future__ import annotations

import re
import sys
import tempfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import cs2gd  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]


def split_args(text: str) -> list[str]:
    """Splits a call's argument text at top-level commas (strings, (), [] and {} are respected)."""
    out, depth, cur, i, n = [], 0, [], 0, len(text)
    while i < n:
        c = text[i]
        if c == '"' or (c == "$" and text[i + 1 : i + 2] == '"') or (c == "@" and text[i + 1 : i + 2] == '"'):
            j = i + (2 if c in "$@" else 1)
            verbatim = c == "@"
            while j < n:
                if text[j] == "\\" and not verbatim:
                    j += 2
                    continue
                if text[j] == '"':
                    break
                j += 1
            cur.append(text[i : j + 1])
            i = j + 1
            continue
        if c == "'":
            j = i + 1
            while j < n and text[j] != "'":
                j += 2 if text[j] == "\\" else 1
            cur.append(text[i : j + 1])
            i = j + 1
            continue
        if c in "([{":
            depth += 1
        elif c in ")]}":
            depth -= 1
        if c == "," and depth == 0:
            out.append("".join(cur).strip())
            cur = []
        else:
            cur.append(c)
        i += 1
    tail = "".join(cur).strip()
    if tail:
        out.append(tail)
    return out


def find_close(text: str, open_index: int) -> int:
    """Index of the parenthesis closing the one at [param open_index]; strings are skipped."""
    depth, i, n = 0, open_index, len(text)
    while i < n:
        c = text[i]
        if c == '"':
            j = i + 1
            while j < n:
                if text[j] == "\\":
                    j += 2
                    continue
                if text[j] == '"':
                    break
                j += 1
            i = j + 1
            continue
        if c == "'":
            j = i + 1
            while j < n and text[j] != "'":
                j += 2 if text[j] == "\\" else 1
            i = j + 1
            continue
        if c == "(":
            depth += 1
        elif c == ")":
            depth -= 1
            if depth == 0:
                return i
        i += 1
    raise ValueError("unbalanced parenthesis")


# Constraint chains (without a trailing argument list) mapped to helper names.
SIMPLE = {
    "Is.True": "NuTrue", "Is.False": "NuFalse", "Is.Null": "NuNull", "Is.Not.Null": "NuNotNull",
    "Is.Empty": "NuEmpty", "Is.Not.Empty": "NuNotEmpty", "Is.Zero": "NuZero", "Is.Unique": "NuUnique",
}
# Constraint chains that take arguments, mapped to (helper, argument count).
WITH_ARGS = {
    "Is.EqualTo": "NuEqual", "Is.Not.EqualTo": "NuNotEqual", "Is.GreaterThan": "NuGreater",
    "Is.GreaterThanOrEqualTo": "NuGreaterOrEqual", "Is.LessThan": "NuLess", "Is.LessThanOrEqualTo": "NuLessOrEqual",
    "Is.InRange": "NuInRange", "Does.Contain": "NuContains", "Does.StartWith": "NuStartsWith",
    "Does.EndWith": "NuEndsWith", "Has.Count.EqualTo": "NuCount", "Is.EquivalentTo": "NuEquivalent",
    "Is.SupersetOf": "NuSuperset", "Is.SameAs": "NuSame", "Is.All.EqualTo": "NuAllEqual",
    "Has.Count.GreaterThan": "NuCountGreater",
}


def convert_constraint(actual: str, constraint: str, message: str | None) -> str | None:
    """Turns one `Assert.That` into a helper call, or None when the constraint is not supported."""
    c = constraint.strip()
    msg = f", {message}" if message else ""
    if c in SIMPLE:
        return f"{SIMPLE[c]}({actual}{msg})"
    m = re.match(r"^((?:Is|Does|Has)\.[A-Za-z.]+?)\(", c)
    if m and m.group(1) in WITH_ARGS:
        close = find_close(c, m.end() - 1)
        args = c[m.end() : close]
        rest = c[close + 1 :]
        within = re.match(r"^\.Within\((.+)\)$", rest.strip())
        if within and m.group(1) == "Is.EqualTo":
            return f"NuWithin({actual}, {args}, {within.group(1)}{msg})"
        if rest.strip():
            return None
        return f"{WITH_ARGS[m.group(1)]}({actual}, {args}{msg})"
    return None


def find_close_brace(text: str, open_index: int) -> int:
    """Index of the `}` closing the `{` at [param open_index]; strings are skipped."""
    depth, i, n = 0, open_index, len(text)
    while i < n:
        c = text[i]
        if c == '"':
            j = i + 1
            while j < n:
                if text[j] == "\\":
                    j += 2
                    continue
                if text[j] == '"':
                    break
                j += 1
            i = j + 1
            continue
        if c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0:
                return i
        i += 1
    raise ValueError("unbalanced brace")


def convert_dict_initializers(src: str) -> str:
    """`new Dictionary<K,V> { ["a"] = 1 }` and `new() { ["a"] = 1 }` become `NuDict("a", 1)`."""
    pattern = re.compile(r"new\s*(?:Dictionary<[^>{]*(?:<[^>]*>)?[^>{]*>)?\s*(?:\(\))?\s*\{\s*\[")
    while True:
        m = pattern.search(src)
        if not m:
            return src
        open_index = src.index("{", m.start())
        close = find_close_brace(src, open_index)
        parts = []
        for entry in split_args(src[open_index + 1 : close]):
            km = re.match(r"^\[(.+?)\]\s*=\s*(.+)$", entry.strip(), re.S)
            if not km:
                raise ValueError("unsupported initializer entry: " + entry)
            parts += [km.group(1), km.group(2)]
        src = src[: m.start()] + "NuDict(" + ", ".join(parts) + ")" + src[close + 1 :]


def convert_asserts(src: str) -> tuple[str, int]:
    """Rewrites every Assert.That statement; returns the new text and the number left unconverted."""
    out, pos, left = [], 0, 0
    while True:
        i = src.find("Assert.That(", pos)
        if i < 0:
            out.append(src[pos:])
            break
        out.append(src[pos:i])
        open_index = i + len("Assert.That")
        close = find_close(src, open_index)
        args = split_args(src[open_index + 1 : close])
        new = None
        if len(args) >= 2:
            new = convert_constraint(args[0], args[1], args[2] if len(args) > 2 else None)
        if new is None:
            left += 1
            out.append(f"/* TODO(nunit2gd): {src[i : close + 1]} */ NuUnsupported()")
        else:
            out.append(new)
        pos = close + 1
    return "".join(out), left


ATTR = re.compile(r"^(?P<indent>\s*)\[(?P<name>Test|TestCase|TestCaseSource|SetUp|TearDown|TestFixture|OneTimeSetUp)\b(?P<args>.*)\]\s*$")


def preprocess(src: str) -> tuple[str, dict[str, list[str]], str]:
    """Strips attributes; returns (C# text, {method name: [TestCase argument texts]}, case source names)."""
    lines = src.splitlines()
    out: list[str] = []
    cases: dict[str, list[str]] = {}
    sources: dict[str, str] = {}
    pending: list[tuple[str, str]] = []
    for line in lines:
        m = ATTR.match(line)
        if m:
            pending.append((m.group("name"), m.group("args").strip()))
            continue
        if line.strip().startswith(("using ", "namespace ")):
            continue
        meth = re.match(r"^(\s*)(public|private|internal)?\s*(static\s+)?(async\s+)?([\w<>\[\],?]+)\s+(\w+)\s*\(", line)
        if pending and meth and meth.group(5) != "class":
            name = meth.group(6)
            kinds = {p[0] for p in pending}
            if "SetUp" in kinds:
                new_name = "BeforeTest"
            elif "TearDown" in kinds:
                new_name = "AfterTest"
            elif kinds & {"Test", "TestCase", "TestCaseSource"}:
                new_name = "Test_" + name
            else:
                new_name = name
            for kind, args in pending:
                if kind == "TestCase":
                    inner = args[1:-1] if args.startswith("(") and args.endswith(")") else args
                    cases.setdefault(new_name, []).append(inner)
                elif kind == "TestCaseSource":
                    sources[new_name] = args
            line = line.replace(f" {name}(", f" {new_name}(", 1)
            pending = []
        elif pending and line.strip() and not line.strip().startswith("///"):
            pending = []
        out.append(line)
    return "\n".join(out), cases, "\n".join(f"{k}={v}" for k, v in sources.items())


def case_literal(args: str) -> str:
    """Translates one [TestCase] argument list into a GDScript array literal through cs2gd."""
    holder = f"public class Tmp {{ object[] Row = new object[] {{ {args} }}; }}"
    with tempfile.TemporaryDirectory() as tmp:
        p = Path(tmp) / "Tmp.cs"
        p.write_text(holder, encoding="utf-8")
        text, _ = cs2gd.convert(p, set())
    m = re.search(r"^var row[^=]*= (.+)$", text, re.M) or re.search(r"^var row\w*\s*:?=\s*(.+)$", text, re.M | re.I)
    if not m:
        m = re.search(r"var \w+[^=]*= (\[.*\])$", text, re.M)
    return m.group(1).strip() if m else "[]"


ENUM_HOMES = {
    "PromptControllerFamily": "PromptTypes.ControllerFamily", "DistrictEra": "DistrictState.DistrictEra",
    "FactionTier": "DistrictState.FactionTier", "QuestCategory": "QuestModels.QuestCategory",
    "TransactionStatus": "WorldTransactionService.TransactionStatus",
}


def fix_names(text: str) -> str:
    """Rewrites C# enum and constant-class names to where the GDScript twins keep them."""
    for old, new in ENUM_HOMES.items():
        text = re.sub(rf"\b{old}\.([a-z0-9_]+)", lambda m, new=new: f"{new}.{m.group(1).upper().replace('PLAY_STATION', 'PLAYSTATION')}", text)
        text = re.sub(rf"(?<![\w.]){old}\b(?!\.)", new, text)
    text = re.sub(r"\bWorldStorage\.load\(", "WorldStorage.load_record(", text)
    text = re.sub(r"\bWorldStorage\.save\(", "WorldStorage.save_record(", text)
    text = re.sub(r"\b(\w+City|WorldCatalog)\.definition\b(?!\()", r"\1.definition()", text)
    text = text.replace("str(Guid.new_guid())", "nu_guid()")
    text = re.sub(r"\b(module|gadget)_slot(\d)", r"\1_slot_\2", text)
    text = re.sub(r"\bWorldContentCatalog\.starter_bike(?!\()", "WorldContentCatalog.starter_bike()", text)
    text = text.replace("InputPromptService.detect_family", "InputPromptLabels.detect_family").replace("InputPromptService.button_label", "InputPromptLabels.button_label")
    text = re.sub(r"(complete_operation\([^()\n]*str\(randi\(\)\)), _store\)", r'\1, "", _store)', text)
    text = re.sub(r"^(\s*)var\((\w+), (\w+)\) = (.+)$", r'\1var _pair = \4\n\1var \2 = _pair["home"]\n\1var \3 = _pair["records"]', text, flags=re.M)
    text = re.sub(r"\bFactionId\.([A-Z_]+)", r"DistrictState.FACTION_\1", text)
    text = re.sub(r"\bHqAmenities\.([A-Z_]+)", r"DistrictState.HQ_\1", text)
    return text


CATALOG_ACCESSORS = {
    "WorldContentCatalog": ["vehicles", "interiors", "residents", "pockets", "quests", "challenges", "side_operations"],
    "EndgameContentCatalog": ["modifiers", "reconstruction_tasks", "remnant_incidents", "archive_simulations"],
}
LINQ_HELPERS = {"first": "nu_first", "first_or_default": "nu_first_or_null", "count": "nu_count_where",
                "distinct": "nu_distinct", "last": "nu_last", "single": "nu_first", "to_list": None, "to_array": None}


def receiver_start(text: str, end: int) -> int:
    """Index where the dotted receiver expression that ends at [param end] begins."""
    i = end
    while i > 0:
        c = text[i - 1]
        if c in ")]":
            close, opener = c, "(" if c == ")" else "["
            depth = 0
            while i > 0:
                i -= 1
                if text[i] == close:
                    depth += 1
                elif text[i] == opener:
                    depth -= 1
                    if depth == 0:
                        break
        elif c.isalnum() or c in "_.":
            i -= 1
        else:
            break
    return i


def fix_linq(text: str) -> str:
    """Catalog accessors get `()`; `.first(f)`, `.count(f)`, `.distinct()` etc. become nu_* helper calls."""
    for cls, names in CATALOG_ACCESSORS.items():
        for n in names:
            text = re.sub(rf"\b{cls}\.{n}\b(?!\()", f"{cls}.{n}()", text)
    text = re.sub(r"\.(to_list|to_array)\(\)", "", text)
    pattern = re.compile(r"\.(first_or_default|first|last|single|count|distinct)\(")
    pos = 0
    while True:
        m = pattern.search(text, pos)
        if not m:
            return text
        open_i = m.end() - 1
        depth, j = 0, open_i
        while j < len(text):
            if text[j] == "(":
                depth += 1
            elif text[j] == ")":
                depth -= 1
                if depth == 0:
                    break
            j += 1
        args = text[open_i + 1 : j].strip()
        name = m.group(1)
        if name == "count" and not args:
            pos = m.end()
            continue
        start = receiver_start(text, m.start())
        recv = text[start : m.start()]
        helper = LINQ_HELPERS[name]
        call = f"{helper}({recv}" + (f", {args}" if args else "") + ")"
        text = text[:start] + call + text[j + 1 :]
        pos = start + 1


def gd_property_methods() -> set:
    """C# property names whose GDScript twin is a zero-argument method (and never a variable).

    The translator writes `roster.Unlocked` as a call `roster.unlocked()` for these, so a test body reads
    the twin the way the game code does.
    """
    funcs, variables = set(), set()
    for path in (ROOT / "scripts").rglob("*.gd"):
        text = path.read_text(encoding="utf-8")
        funcs.update(re.findall(r"^(?:static\s+)?func\s+([a-z_0-9]+)\(\)", text, re.M))
        variables.update(re.findall(r"^(?:@export[^\n]*\s)?(?:static\s+)?(?:var|const)\s+([A-Za-z_0-9]+)", text, re.M))
    snake_only = {f for f in funcs if f not in variables and f.upper() not in variables}
    names = set()
    for path in (ROOT / "scripts").rglob("*.cs"):
        for m in re.finditer(r"public\s+(?:static\s+)?(?:override\s+)?[\w<>\[\]?,. ]+?\s+(\w+)\s*(?:=>|\{\s*get)", path.read_text(encoding="utf-8-sig")):
            if cs2gd.snake(m.group(1)) in snake_only:
                names.add(m.group(1))
    return names


def translate(path: Path) -> tuple[str, int, int]:
    """Returns (GDScript text, unconverted asserts, TODO markers) for one NUnit file."""
    src = path.read_text(encoding="utf-8-sig")
    # The GDScript stores are synchronous: drop async/await and the `Async` method-name suffix.
    src = re.sub(r"\basync\s+Task<([^>]+(?:<[^>]*>)?)>", r"\1", src)
    src = re.sub(r"\basync\s+Task\b", "void", src)
    src = re.sub(r"\bawait\s+", "", src)
    # Several attributes on one line, and C# range indexing `x[10..]`.
    src = re.sub(r"\]\s*\[(TestCase|Test)\b", r"]\n[\1", src)
    src = re.sub(r"(\w)\[(\d+)\.\.\]", r"\1.Substring(\2)", src)
    # C# null-forgiving `!` and discard lambdas `_ =>` have no GDScript meaning.
    src = re.sub(r"(?<=[\w)\]])!(?=[.\[;,)\s])", "", src)
    src = re.sub(r"\b_\s*=>", "__x =>", src)
    src = re.sub(r"\b(\w+?)Async\(", r"\1(", src)
    src = convert_dict_initializers(src)
    src, left = convert_asserts(src)
    src, cases, sources = preprocess(src)
    with tempfile.TemporaryDirectory() as tmp:
        p = Path(tmp) / path.name
        p.write_text(src, encoding="utf-8")
        text, todos = cs2gd.convert(p, gd_property_methods())
    text = fix_linq(fix_names(text))
    text = re.sub(r"\bChallengeType\.race\b", "WorldContentModels.ChallengeType.RACE", text)
    text = re.sub(r"\bChallengeType\.operative_puzzle\b", "WorldContentModels.ChallengeType.OPERATIVE_PUZZLE", text)
    text = re.sub(r"\bChallengeType\.discovery_trail\b", "WorldContentModels.ChallengeType.DISCOVERY_TRAIL", text)
    # Ledger tables are static in C# and instance members in GDScript.
    text = re.sub(r"\b(\w+Progress)\.(objectives|formations)\b", r"\1.new().\2", text)
    # LevelCatalog rows are dictionaries in GDScript; LINQ/List `Count` is `size()`.
    text = text.replace("LevelCatalog.get(", "LevelCatalog.get_entry(")
    text = re.sub(r"\bentry\.(number|title|scene_path)\b", r'entry["\1"]', text)
    text = re.sub(r"\bentry\.required_abilities\.count\(\)", 'entry["abilities"].size()', text)
    text = re.sub(r"(?<!LevelCatalog)\.count\(\)", ".size()", text)
    # Small library differences: LINQ Where/Select, Substring, and a helper named like a Godot callback.
    text = text.replace(".where(", ".filter(").replace(".select(", ".map(").replace(".substring(", ".substr(")
    text = re.sub(r"\b_ready\b", "_finished_path", text)
    text = text.replace("static func _finished_path(", "func _finished_path(")
    text = re.sub(r"\.objective\.(key|text)\b", r".objective().\1", text)
    text = re.sub(r'(" \+ )(slot)\b', r"\1str(\2)", text)
    # `return nu_x(...)` in an expression-bodied test: the helpers return nothing.
    text = re.sub(r"return (nu_\w+\()", r"\1", text)
    # Suite base class instead of the plain script header.
    text = re.sub(r"^extends \w+$", 'extends "res://tests/support/nunit_suite.gd"', text, count=1, flags=re.M)
    text = re.sub(r"^class_name \w+\n", "", text, count=1, flags=re.M)
    text = text.replace("func before_test_(", "func before_test(").replace("func _before_test(", "func before_test(")
    text = text.replace("func _after_test(", "func after_test(")
    for name, rows in cases.items():
        gd_name = cs2gd.snake(name)
        literal = "[" + ", ".join(case_literal(r) for r in rows) + "]"
        m = re.search(rf"^func {gd_name}\(([^)]*)\)", text, re.M)
        if m:
            params = m.group(1)
            new_params = (params + ", " if params.strip() else "") + f"test_parameters := {literal}"
            text = text[: m.start(1)] + new_params + text[m.end(1) :]
    if sources:
        text = f"## TestCaseSource methods need a hand port: {sources!r}\n" + text
    return text, left, todos + text.count("TODO(nunit2gd)")


def main() -> int:
    cs2gd.KNOWN_CLASSES.update(cs2gd.scan_class_names())
    cs2gd.CONST_NAMES.update(cs2gd.scan_const_names())
    status = 0
    for name in sys.argv[1:]:
        path = Path(name)
        try:
            text, left, todos = translate(path)
        except (SyntaxError, ValueError) as err:
            print(f"{path}: cannot translate: {err}", file=sys.stderr)
            status = 1
            continue
        (ROOT / "tests" / "ported").mkdir(exist_ok=True)
        target = ROOT / "tests" / "ported" / ("test_" + cs2gd.snake(path.stem.removesuffix("Tests")) + ".gd")
        target.write_text(text, encoding="utf-8", newline="\n")
        print(f"{path.name} -> {target.name} (asserts left {left}, TODO {todos})")
    return status


if __name__ == "__main__":
    sys.exit(main())
