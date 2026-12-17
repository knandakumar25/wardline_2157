# Technology and commands

- Unity (URP 2D), C#. The Editor version is in `AxiomForce/ProjectSettings/ProjectVersion.txt`.
- Saves: local SQLite, opened by `Scripts/Runtime/LocalPlayerSaves.cs`. No sign-in screen. The only online service is an optional silent EOS Device ID login (`Scripts/Runtime/EpicConnection.cs`, `Scripts/Eos/`), which compiles out without the plugin and carries no saves.

Run from this repository's root, with the project open in the Windows Editor:

```powershell
unity open AxiomForce
unity command test run --mode playmode --filter <class or method> --async-tests true --project-path AxiomForce  # or --mode editor
unity command test status --project-path AxiomForce
dotnet test "shared/PixelSpace/Dotnet~/Tests/PixelSpace.Tests.csproj"
```

Run only the tests the change affects; the full run (`--mode all`, no filter) only when the owner asks. They must pass and the Unity console must show 0 errors. Say which tests ran.
