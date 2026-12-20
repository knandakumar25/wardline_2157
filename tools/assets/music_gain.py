"""Measure all Wardline score cues and write the playback gain table.

Run with ffmpeg on PATH:

    python tools/assets/music_gain.py

Inputs are the Ogg masters named by the WardlineScore catalog. The output retains the
gain-table schema, with a separate target for the three score beds under dialogue.
Gameplay and supporting cues target -29 LUFS before route attenuation.

Gain rule: target minus decoded loudness, clamped to +/- ``MAX_GAIN_DB`` and capped so the true
peak stays at or below ``CEILING_DBTP`` (the Music bus has no limiter). Files are never
re-encoded. If a file is missing or cannot be measured, the existing table is left unchanged
and the script exits 1.
"""
import hashlib
import json
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from audit_audio import measure  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
# assets/... paths are relative to the Unity Resources folder.
ROOT = REPO / 'AxiomForce/Assets/AxiomForce/Resources'
# About 9 LU under mission speech (-20 LUFS after MissionSpeechQueue's -2 dB offset).
MUSIC_LUFS = -29.0
CINEMATIC_LUFS = -36.0
# Largest boost or cut; same value as MusicGain.MaxGainDb (C#).
MAX_GAIN_DB = 30.0
# Highest true peak allowed after the gain, since the Music bus has no limiter.
CEILING_DBTP = -1.0
OUT = ROOT / 'assets/audio/music_gain.json'


def music_files():
    """Pair each expected score path with its playback target in LUFS."""
    missions = [f'mission-{number:02}' for number in range(1, 13)]
    cinematic = [f'cinematic-act-{act}' for act in range(1, 4)]
    support = ['menu', 'exploration', 'side-operation', 'results', 'act-card', 'credits']
    return {
        f'assets/music/wardline/{cue}.ogg': CINEMATIC_LUFS if cue in cinematic else MUSIC_LUFS
        for cue in missions + cinematic + support
    }


def plan(loudness, true_peak, target=MUSIC_LUFS):
    """Return the gain in dB for one track; see the module docstring."""
    gain = max(-MAX_GAIN_DB, min(MAX_GAIN_DB, target - loudness))
    return round(min(gain, CEILING_DBTP - true_peak), 2)


def main():
    """Measure each music track and write the gain table; exit 1 on any missing or unmeasurable file."""
    files, problems = {}, []
    for rel, target in music_files().items():
        path = ROOT / rel
        if not path.is_file():
            problems.append(f'missing {rel}')
            continue
        figures = measure(path)
        loudness, peak = figures.get('loudness_lufs'), figures.get('true_peak_dbtp')
        if not isinstance(loudness, float) or not isinstance(peak, float) or not math.isfinite(peak):
            problems.append(f'cannot measure {rel}: {figures.get("error") or (loudness, peak)}')
            continue
        files['res://' + rel] = {'gain_db': plan(loudness, peak, target), 'target_lufs': target, 'loudness_lufs': loudness,
                                 'true_peak_dbtp': peak,
                                 'sha256': hashlib.sha256(path.read_bytes()).hexdigest()}
    if problems or not files:
        # Keep the existing table rather than write a partial or empty one.
        print('\n'.join(problems) or 'no Wardline score cues')
        sys.exit(1)
    table = {'target_lufs': MUSIC_LUFS, 'max_gain_db': MAX_GAIN_DB, 'ceiling_dbtp': CEILING_DBTP, 'files': files}
    OUT.write_text(json.dumps(table, indent=1, ensure_ascii=False) + '\n', encoding='utf-8')
    for res, entry in files.items():
        print(f'{entry["gain_db"]:+6.1f} dB  {res}')


if __name__ == '__main__':
    main()
