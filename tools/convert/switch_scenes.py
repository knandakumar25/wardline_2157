"""Points scenes at the GDScript twins of C# scripts (the "final switch" for scenes).

For every .tscn/.tres it finds `[ext_resource type="Script" path="res://.../X.cs"]`, resolves the twin
(same class_name, or the snake_case file name beside it), swaps the path and uid, renames the node
properties that were C# [Export]s (PascalCase to snake_case) and renames `[connection method=...]` handlers
on nodes that use the switched script. Run without --apply for a report only.

Usage: python tools/convert/switch_scenes.py [--apply]
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import cs2gd  # noqa: E402

ROOT = cs2gd.ROOT


def twin_map() -> dict[str, Path]:
    """Maps every C# script's res:// path to its GDScript twin (matched by class_name, else snake-case name)."""
    by_class: dict[str, Path] = {}
    for gd in (ROOT / "scripts").rglob("*.gd"):
        m = re.search(r"^class_name\s+(\w+)", gd.read_text(encoding="utf-8"), re.M)
        if m:
            by_class[m.group(1)] = gd
    out = {}
    for cs in (ROOT / "scripts").rglob("*.cs"):
        gd = by_class.get(cs.stem)
        if gd is None:
            cand = cs.with_name(cs2gd.snake(cs.stem) + ".gd")
            gd = cand if cand.exists() else None
        if gd is not None:
            out[cs.relative_to(ROOT).as_posix()] = gd
    return out


def cs_exports(cs: Path) -> list[str]:
    """PascalCase names of the [Export] properties/fields of a C# script."""
    text = cs.read_text(encoding="utf-8-sig")
    names = []
    for m in re.finditer(r"\[Export[^\]]*\]\s*(?:public|internal|private|protected)?\s*(?:static\s+)?[\w<>\[\]?,. ]+?\s+(\w+)\s*(?:\{|=|;)", text):
        names.append(m.group(1))
    return names


def gd_uid(gd: Path) -> str | None:
    """The uid:// of a .gd file from its .uid companion."""
    uid = Path(str(gd) + ".uid")
    return uid.read_text().strip() if uid.exists() else None


def process(path: Path, twins: dict[str, Path], apply: bool, report: list[str]) -> None:
    """Rewrites one scene or resource file in place when [apply]."""
    text = path.read_text(encoding="utf-8")
    ext = {}  # id -> (cs path, gd path)
    for m in re.finditer(r'\[ext_resource ([^\]]*)\]', text):
        attrs = m.group(1)
        p = re.search(r'path="res://([^"]+\.cs)"', attrs)
        if p and 'type="Script"' in attrs:
            ident = re.search(r'\bid="([^"]+)"', attrs).group(1)
            gd = twins.get(p.group(1))
            if gd is None:
                report.append(f"NO TWIN {path.relative_to(ROOT)}: {p.group(1)}")
            else:
                ext[ident] = (p.group(1), gd)
    if not ext:
        return
    new = text
    for ident, (cs_path, gd) in ext.items():
        pat = re.compile(r'\[ext_resource ([^\]]*?path="res://' + re.escape(cs_path) + r'"[^\]]*)\]')
        def sub(m, gd=gd):
            attrs = m.group(1)
            attrs = re.sub(r'path="[^"]+"', f'path="res://{gd.relative_to(ROOT).as_posix()}"', attrs)
            uid = gd_uid(gd)
            if uid:
                attrs = re.sub(r'uid="[^"]+"', f'uid="{uid}"', attrs) if 'uid="' in attrs else attrs
            else:
                attrs = re.sub(r'\s*uid="[^"]+"', "", attrs)
                report.append(f"NO UID {gd.relative_to(ROOT)} (uid attribute dropped in {path.name})")
            return f"[ext_resource {attrs}]"
        new = pat.sub(sub, new)
    # node blocks
    blocks = re.split(r'(?m)^(?=\[(?:node|connection|sub_resource|resource|editable|ext_resource|gd_scene|gd_resource)\b)', new)
    node_script: dict[str, str] = {}  # node path key -> script id
    out = []
    for block in blocks:
        m = re.match(r'\[node name="([^"]+)"(?: type="[^"]*")?(?: parent="([^"]*)")?', block)
        if m:
            s = re.search(r'(?m)^script = ExtResource\("([^"]+)"\)', block)
            if s and s.group(1) in ext:
                name, parent = m.group(1), m.group(2)
                key = name if parent is None else (name if parent == "." else f"{parent}/{name}")
                node_script[key] = s.group(1)
                exports = {cs2gd_name: cs2gd.snake(cs2gd_name) for cs2gd_name in cs_exports(ROOT / ext[s.group(1)][0])}
                def fix(line_m, exports=exports):
                    return f"{exports[line_m.group(1)]} = " if line_m.group(1) in exports else line_m.group(0)
                block = re.sub(r'(?m)^([A-Z]\w*) = ', fix, block)
        out.append(block)
    new = "".join(out)
    # connections: method names on switched nodes
    def conn(m):
        to = m.group(2)
        if to in node_script:
            return m.group(0).replace(f'method="{m.group(3)}"', f'method="{cs2gd.snake(m.group(3))}"')
        return m.group(0)
    new = re.sub(r'\[connection signal="([^"]+)" from="[^"]*" to="([^"]*)" method="([^"]+)"[^\]]*\]', conn, new)
    if new != text:
        report.append(f"{'SWITCHED' if apply else 'would switch'} {path.relative_to(ROOT)} ({len(ext)} script(s))")
        if apply:
            path.write_text(new, encoding="utf-8", newline="\n")


def main() -> int:
    apply = "--apply" in sys.argv
    twins = twin_map()
    report: list[str] = []
    for ext in ("*.tscn", "*.tres"):
        for path in sorted(ROOT.rglob(ext)):
            if any(part in (".godot", "addons", "reference") for part in path.relative_to(ROOT).parts):
                continue
            process(path, twins, apply, report)
    print("\n".join(report))
    return 0


if __name__ == "__main__":
    sys.exit(main())
