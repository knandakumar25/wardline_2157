"""Builds the EOS startup library (addons/eos_android/bin/eos-startup.aar) with Gradle. Not a game export.

    python -I tools/build_eos_android_plugin.py

Needs Epic's SDK (tools/setup_eos_sdk.py), a JDK 17 (JAVA_HOME, else the one Godot downloaded) and the
Android SDK with platforms/android-36 and build-tools/36.1.0 (ANDROID_HOME, else the default folder).
The Gradle wrapper is taken from Godot's installed Android export template, so none is committed.
Gradle downloads itself and the build's dependencies on the first run.
"""

import os
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PROJECT = ROOT / "addons" / "eos_android" / "android"
OUTPUT = ROOT / "addons" / "eos_android" / "bin" / "eos-startup.aar"
TEMPLATE = Path(os.environ.get("APPDATA", "")) / "Godot/export_templates/4.8.stable.mono/android_source.zip"
WRAPPER_FILES = ("gradlew", "gradlew.bat", "gradle/wrapper/gradle-wrapper.jar", "gradle/wrapper/gradle-wrapper.properties")


def find(variable: str, fallback: Path, marker: str) -> Path:
    """The folder named by the environment variable if it holds ``marker``, else ``fallback``."""
    for folder in (os.environ.get(variable), fallback):
        if folder and (Path(folder) / marker).exists():
            return Path(folder)
    sys.exit(f"{variable} is not set to a usable folder and {fallback} has no {marker}.")


def main() -> int:
    """Unpacks the wrapper, runs the release build and copies the AAR. Returns Gradle's exit code."""
    java = find("JAVA_HOME", Path(os.environ.get("APPDATA", "")) / "Godot/java-sdk-17", "bin")
    sdk = find("ANDROID_HOME", Path(os.environ.get("LOCALAPPDATA", "")) / "Android/Sdk", "platforms/android-36")
    wrapper = PROJECT / ".wrapper"
    with zipfile.ZipFile(TEMPLATE) as template:
        template.extractall(wrapper, members=WRAPPER_FILES)
    # The template's download timeout is short; a slow connection needs longer.
    with (wrapper / WRAPPER_FILES[-1]).open("a", encoding="utf-8") as properties:
        properties.write("\nnetworkTimeout=180000\n")
    script = wrapper / ("gradlew.bat" if os.name == "nt" else "gradlew")
    command = [str(script)] if os.name == "nt" else ["sh", str(script)]
    environment = dict(os.environ, JAVA_HOME=str(java), ANDROID_HOME=str(sdk))
    if os.name == "nt":
        # Trust the certificates Windows trusts, so downloads work where HTTPS is inspected locally. Still verified.
        options = os.environ.get("JAVA_TOOL_OPTIONS", "")
        environment["JAVA_TOOL_OPTIONS"] = f"{options} -Djavax.net.ssl.trustStoreType=Windows-ROOT".strip()
    code = subprocess.call(command + ["-p", str(PROJECT), "assembleRelease", "--no-daemon"], env=environment)
    if code == 0:
        OUTPUT.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(PROJECT / "build/outputs/aar/eos-startup-release.aar", OUTPUT)
        print(f"Wrote {OUTPUT}")
    return code


if __name__ == "__main__":
    sys.exit(main())
