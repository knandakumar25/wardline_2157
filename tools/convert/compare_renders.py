"""Compares two folders (or two filename prefixes) of rendered cutscene frames.

Usage: python tools/convert/compare_renders.py <prefix A> <prefix B> <seconds,seconds,...>

For each timestamp it loads "<prefix>_<seconds>.png" from both sides and prints the share of pixels
that differ by more than a small tolerance and the largest channel difference. A difference of 0%
means the two stages draw identically at that time. Never writes into reference/screenshots/.
"""
import sys

import numpy as np
from PIL import Image

TOLERANCE = 3  # channel values; absorbs rounding between float and half-float colour maths


def compare(prefix_a: str, prefix_b: str, second: str, ignore: tuple | None = None) -> tuple[float, int]:
    """Returns (share of differing pixels, largest channel difference) for one timestamp.

    [ignore] is an optional (x0, y0, x1, y1) rectangle left out of the comparison, used for the one
    label that still reads the C# input service (see verify_stage.py --ignore-skip-label)."""
    a = np.asarray(Image.open(f"{prefix_a}_{second}.png").convert("RGBA"), dtype=np.int16)
    b = np.asarray(Image.open(f"{prefix_b}_{second}.png").convert("RGBA"), dtype=np.int16)
    if a.shape != b.shape:
        return 1.0, 255
    diff = np.abs(a - b)
    if ignore:
        x0, y0, x1, y1 = ignore
        diff[y0:y1, x0:x1] = 0
    return float((diff.max(axis=2) > TOLERANCE).mean()), int(diff.max())


def main() -> int:
    """Prints one line per timestamp; exit code 1 when any frame differs by more than 0.1%."""
    prefix_a, prefix_b, seconds = sys.argv[1], sys.argv[2], sys.argv[3].split(",")
    worst = 0.0
    for second in seconds:
        share, peak = compare(prefix_a, prefix_b, second)
        worst = max(worst, share)
        print(f"t={second:>6}s  differing pixels {share * 100:6.3f}%  max channel diff {peak}")
    return 1 if worst > 0.001 else 0


if __name__ == "__main__":
    sys.exit(main())
