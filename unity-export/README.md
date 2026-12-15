# Unity exports

Exports run only after the owner names a target. They run locally through `export.ps1` with the installed Unity Editor, never through GitHub Actions, on start-up, or as part of testing.

```powershell
$env:UNITY_EDITOR = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
./export.ps1               # prints usage and exits (inert)
./export.ps1 linux         # one target: linux, windows, android, macos or ios
```

| Target | Output |
|---|---|
| `linux` | `Builds/linux/AxiomForce.x86_64` |
| `windows` | `Builds/windows/AxiomForce.exe` |
| `android` | `Builds/android/AxiomForce.aab` |
| `macos` | `Builds/macos/AxiomForce.app` (unsigned; sign and notarize on a Mac) |
| `ios` | `Builds/ios/xcode-project` (Xcode project handoff, not an IPA) |

There is no web target: the Epic plugin does not run in a browser.

**Requirements:**
- The Unity project is in `AxiomForce/`.
- Unity Editor 6000.7.0f1 (see `AxiomForce/ProjectSettings/ProjectVersion.txt`) with the build module for the chosen target installed through Unity Hub, and `UNITY_EDITOR` set to its `Unity.exe`.
- A signed-in Unity license on this machine.

**How a build runs:**
- `unity-export/export.ps1` calls `AxiomForce.Editor.BuildScript.PerformBuild`, which builds every enabled Build Settings scene.
- iOS and macOS signing, notarization and archiving are done on a Mac, not by this script.
- The setup is adapted from Wardline: Circuit 2157's (`../axiom_force_racing/export/`).

**Before any `android` export:**
- Run the app-store compliance check described in the workspace `AGENTS.md`.
- Android and iOS store settings, such as package name, signing and permissions, are set in Phase 15 of `docs/UNITY_CONVERSION_PLAN.md`.
