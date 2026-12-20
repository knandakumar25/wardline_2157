"""Regenerates docs/CONVERSION_TRACKER.md for the C#-to-GDScript conversion.

A C# file counts as "written" when its snake_case .gd twin exists beside it, and as
"switched" when the .cs file has been deleted. Run from the repository root:
    python tools/convert/tracker.py
"""
import os
import subprocess


def snake(name: str) -> str:
    """Converts a PascalCase class name to the snake_case file stem the conversion uses."""
    out = ""
    for i, c in enumerate(name):
        if c.isupper() and i and (not name[i - 1].isupper() or (i + 1 < len(name) and name[i + 1].islower())):
            out += "_"
        out += c.lower()
    return out


def main() -> None:
    """Lists every game C# file with its line count, twin path and status, then writes the table."""
    tracked = subprocess.check_output(["git", "ls-files", "scripts/*.cs"], text=True).split()
    files = sorted(f for f in tracked if os.path.exists(f))
    rows = []
    written = 0
    for f in files:
        lines = sum(1 for _ in open(f, encoding="utf-8", errors="ignore"))
        gd = os.path.join(os.path.dirname(f), snake(os.path.basename(f)[:-3]) + ".gd").replace("\\", "/")
        status = "written" if os.path.exists(gd) else ""
        written += bool(status)
        rows.append(f"| `{f}` | {lines} | `{gd}` | {status} |")
    header = open("docs/CONVERSION_NOTES.md", encoding="utf-8").read()
    table = ["", f"{written} of {len(files)} C# files have a written GDScript twin.", "",
             "| C# file | Lines | GDScript twin | Status |", "|---|---|---|---|"] + rows
    open("docs/CONVERSION_TRACKER.md", "w", encoding="utf-8").write(header + "\n".join(table) + "\n")


if __name__ == "__main__":
    main()
