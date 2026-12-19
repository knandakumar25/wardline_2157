# Unity exports

Exports run only after the owner names a target. They run locally through `export.ps1` with the installed Unity Editor, never through GitHub Actions, on start-up, or as part of testing.

```powershell
$env:UNITY_EDITOR = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
./export.ps1               # prints usage and exits (inert)
./export.ps1 windows       # the only target
```

| Target | Output |
|---|---|
| `windows` | `Builds/windows/AxiomForce.exe` |

Windows is the only export target (owner, 2026-12-18). The Linux, Android, macOS and iOS targets were removed, and there is no web target.

**Requirements:**
- The Unity project is in `AxiomForce/`.
- Unity Editor 6000.7.0f1 (see `AxiomForce/ProjectSettings/ProjectVersion.txt`) with the Windows build module installed through Unity Hub, and `UNITY_EDITOR` set to its `Unity.exe`.
- A signed-in Unity license on this machine.

**How a build runs:**
- `unity-export/export.ps1` calls `AxiomForce.Editor.BuildScript.PerformBuild`, which builds every enabled Build Settings scene.
