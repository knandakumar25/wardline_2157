"""Unpacks the speech model that checks voice messages into thirdparty/vosk/model/.

The model is 40 MB and stays out of Git. Download vosk-model-small-en-us-0.15.zip (Apache 2.0) from
https://alphacephei.com/vosk/models, then run once after a fresh clone:

    python -I tools/setup_voice_model.py <path to the zip>

It replaces thirdparty/vosk/ and writes nothing anywhere else. Without it the game has no voice chat.
"""

import hashlib
import shutil
import sys
import zipfile
from pathlib import Path

NAME = "vosk-model-small-en-us-0.15"
SHA256 = "30f26242c4eb449f948e42cb302dd7a686cb29a3423a8367f99ff41780942498"
TARGET = Path(__file__).resolve().parent.parent / "thirdparty" / "vosk"


def main(argv: list[str]) -> int:
    """Checks the zip against its known hash, then unpacks it. Returns the process exit code."""
    if len(argv) != 2:
        print(__doc__)
        return 2
    archive = Path(argv[1])
    if hashlib.sha256(archive.read_bytes()).hexdigest() != SHA256:
        print("This is not the expected model zip; nothing was changed.")
        return 1
    if TARGET.exists():
        shutil.rmtree(TARGET)
    TARGET.mkdir(parents=True)
    with zipfile.ZipFile(archive) as zipped:
        zipped.extractall(TARGET)
    (TARGET / NAME).rename(TARGET / "model")
    # Godot must not import the model's files.
    (TARGET / ".gdignore").write_text("")
    print(f"Unpacked to {TARGET / 'model'}.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
