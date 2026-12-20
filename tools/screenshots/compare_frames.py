"""Compare two folders of captured frames, picture by picture.

Usage (with Pillow and numpy available):
    python compare_frames.py <reference frames folder> <new frames folder> [channel_tolerance]

For example the reference folder reference/screenshots/level1_arrival/1920x1080/frames against a capture of
the same screen. Frames are matched by file name. For each pair it prints the share of the whole frame and of the
middle rows (130 to 960, which leaves out most of the HUD) whose largest channel difference exceeds the tolerance
(default 32), plus the mean absolute difference. It measures and does not judge: the exit code is always 0.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image


def main() -> int:
    """Prints one line of difference measures for every frame name present in both folders."""
    reference, actual = Path(sys.argv[1]), Path(sys.argv[2])
    tol = int(sys.argv[3]) if len(sys.argv) > 3 else 32
    for expected in sorted(reference.glob("*.png")):
        new = actual / expected.name
        if not new.exists():
            continue
        a = np.asarray(Image.open(expected).convert("RGB")).astype(int)
        b = np.asarray(Image.open(new).convert("RGB")).astype(int)
        d = np.abs(a - b)
        peak = d.max(axis=2)
        print(f"{expected.name} whole>{tol}: {100 * (peak > tol).mean():5.1f}%  middle rows>{tol}: "
              f"{100 * (peak[130:960] > tol).mean():5.1f}%  mean abs {d.mean():5.1f}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
