"""Converts one C# stage or overlay with cs2gd.py and proves the GDScript draws the same pictures.

Steps: (1) translate scripts/ui/<Name>.cs to scripts/ui/<snake_name>.gd, (2) render the C# stage and
the GDScript stage at the same timestamps in a normal Godot window (render_stage.gd), (3) compare the
frames pixel by pixel (compare_renders.py). Needs `dotnet build AxiomForce.sln` to have run, and the
project imported. Frames go to the scratch folder given by --out, never into the repository.

Usage:
    python tools/convert/verify_stage.py TokyoStage [--times 0,5,12] [--out <folder>] [--keep-existing]
"""
from __future__ import annotations

import argparse
import re
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import cs2gd  # noqa: E402
import compare_renders  # noqa: E402

ROOT = cs2gd.ROOT
GODOT = Path(r"C:\Users\karthiknk21\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe")
DEFAULT_TIMES = "0,2,5,8,12,16,20,25,30,36,42,48,55,62"


def render(script: str, prefix: Path, times: str) -> int:
    """Runs render_stage.gd for one script; returns the Godot exit code."""
    cmd = [str(GODOT), "--path", str(ROOT), "--script", "tools/convert/render_stage.gd", "--",
           script, str(prefix).replace("\\", "/"), times]
    proc = subprocess.Popen(cmd, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    try:
        # A script that fails to load makes Godot wait forever, so the run is capped and that process killed.
        proc.communicate(timeout=90)
        return proc.returncode
    except subprocess.TimeoutExpired:
        proc.kill()
        proc.communicate()
        return 124


def main() -> int:
    """Returns 0 when every compared frame matches (at most 0.1% differing pixels)."""
    ap = argparse.ArgumentParser()
    ap.add_argument("name", help="C# class file name without extension, e.g. TokyoStage")
    ap.add_argument("--times", default=None,
                    help="seconds to compare; for an overlay the default is spread over its Duration, starting at 4 percent "
                         "because its first second contains a real-time effect that Seek does not control")
    ap.add_argument("--out", default=str(Path.home() / "AppData/Local/Temp/cs2gd_renders"))
    ap.add_argument("--ignore-skip-label", action="store_true",
                    help="leave the top-right Skip button (x 1480-1920, y 0-120) out of the comparison: its text comes "
                         "from the input service, which is still a C# autoload whose methods the GDScript twin cannot call "
                         "inside a SceneTree script run")
    ap.add_argument("--keep-existing", action="store_true", help="do not regenerate the .gd file")
    args = ap.parse_args()
    cs_path = ROOT / "scripts" / "ui" / f"{args.name}.cs"
    duration = re.search(r"const double Duration\s*=\s*([\d.]+)", cs_path.read_text(encoding="utf-8-sig"))
    if duration:  # an overlay: pick times inside its timeline and skip the not-yet-converted Skip label
        total = float(duration.group(1))
        args.ignore_skip_label = True
        if args.times is None:
            args.times = ",".join(f"{total * f:.1f}".rstrip("0").rstrip(".") for f in (0.04, 0.12, 0.3, 0.5, 0.75, 0.97))
    args.times = args.times or DEFAULT_TIMES
    gd_path = cs2gd.target_path(cs_path)
    if not args.keep_existing:
        text, todos = cs2gd.convert(cs_path)
        gd_path.write_text(text, encoding="utf-8", newline="\n")
        print(f"translated {cs_path.name} -> {gd_path.name} ({todos} TODO)")
    out = Path(args.out)
    out.mkdir(parents=True, exist_ok=True)
    cs_prefix, gd_prefix = out / f"{args.name}_cs", out / f"{args.name}_gd"
    code_cs = render(f"res://scripts/ui/{cs_path.name}", cs_prefix, args.times)
    code_gd = render(f"res://scripts/ui/{gd_path.name}", gd_prefix, args.times)
    if code_cs or code_gd:
        print(f"render failed (C# exit {code_cs}, GDScript exit {code_gd})")
        return 2
    worst = 0.0
    for second in args.times.split(","):
        share, peak = compare_renders.compare(str(cs_prefix), str(gd_prefix), second, (1480, 0, 1920, 120) if args.ignore_skip_label else None)
        worst = max(worst, share)
        print(f"  t={second:>5}s  differing {share * 100:6.3f}%  max diff {peak}")
    print("MATCH" if worst <= 0.001 else "DIFFERENT")
    return 0 if worst <= 0.001 else 1


if __name__ == "__main__":
    sys.exit(main())
