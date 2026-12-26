"""Unpacks the parts of Epic's EOS C# SDK that the game builds with into thirdparty/eos_sdk/.

The repository is public and Epic's SDK may not be redistributed, so thirdparty/eos_sdk/ is
git-ignored. Run this once after a fresh clone, with the SDK zip downloaded from the Epic
Developer Portal (EOS C# SDK, version in SDK_VERSION):

    python -I tools/setup_eos_sdk.py <path to EOS-SDK-CSharp-...zip>

It replaces thirdparty/eos_sdk/ and writes nothing anywhere else.
"""

import shutil
import sys
import zipfile
from pathlib import Path

# The release the game was built against; another one may rename types.
SDK_VERSION = "1.20.1.3"
# Zip entries to keep: the C# sources, the native libraries for every platform, and the notices.
# The samples stay out (their C# would be compiled into the game), as do the tools and debug symbols.
WANTED_PREFIXES = ("SDK/Source/", "SDK/Bin/", "ThirdPartyNotices/")
# The Windows library the build copies; a zip without it is not the SDK.
WANTED_FILES = ("SDK/Bin/EOSSDK-Win64-Shipping.dll",)
ROOT = Path(__file__).resolve().parent.parent
TARGET = ROOT / "thirdparty" / "eos_sdk"


def wanted(name: str) -> bool:
    """True when the zip entry is a file the build or the export needs."""
    return not name.endswith("/") and (name in WANTED_FILES or name.startswith(WANTED_PREFIXES))


def main(argv: list[str]) -> int:
    """Checks the zip, then unpacks the wanted entries. Returns the process exit code."""
    if len(argv) != 2:
        print(__doc__)
        return 2
    archive = Path(argv[1])
    if SDK_VERSION not in archive.name:
        print(f"Warning: expected SDK {SDK_VERSION}, got {archive.name}.")
    with zipfile.ZipFile(archive) as bundle:
        names = [name for name in bundle.namelist() if wanted(name)]
        if not all(name in names for name in WANTED_FILES):
            print("This zip is not the EOS C# SDK: the Windows library is missing.")
            return 1
        if TARGET.exists():
            shutil.rmtree(TARGET)
        TARGET.mkdir(parents=True)
        # ZipFile.extractall drops drive letters and ".." from entry names.
        bundle.extractall(TARGET, members=names)
    # Keeps Godot from importing anything in here; the C# build still reads the sources.
    (TARGET / ".gdignore").write_text("", encoding="utf-8")
    print(f"Unpacked {len(names)} files into {TARGET}.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
