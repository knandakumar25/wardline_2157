# Technology and commands

- Godot 4.8 (mono build, C# and GDScript). `project.godot` records the feature level (4.7); the editor in use is `C:\Users\karthiknk21\Desktop\Godot_v4.8-stable_mono_win64\`. Rendering is 2D.
- Most game code is C# in `scripts/` (built by `AxiomForce.csproj`); scene glue and some tests are GDScript.
- Saves: one local, signed JSON file, `user://saves/local/saves.json` (`scripts/managers/LocalSaveStore.cs`), with the previous write kept as `.bak`. No sign-in, no network.
- Unity was dropped on 2026-12-19. The last Unity tree is commit `d7a613ca` on `main` (the old `unity-final` tag was deleted on 2026-12-19); read a file from it with `git show d7a613ca:<path>`.

Run from this repository's root (PowerShell). `$G` is the Godot console executable named above.

```powershell
dotnet build AxiomForce.sln                          # build the C# scripts first; Godot needs the build for C# classes
$env:DOTNET_ROLL_FORWARD = "Major"                   # the NUnit project targets .NET 10; only .NET 11 may be installed
dotnet test tests/AxiomForce.Tests --filter "FullyQualifiedName~<class or method>"   # engine-free rules (NUnit)
& $G --headless --path . --import                    # import assets (fonts need a window: run without --headless if fonts fail)
& $G --headless --path . res://scenes/<scene>.tscn --quit-after 150                   # smoke-load one scene
& $G --headless --path . -s addons/gdUnit4/bin/GdUnitCmdTool.gd --add res://tests/<file>.gd --ignoreHeadlessMode   # GDScript tests (GdUnit4)
```

Run only the tests the change affects; the full run (`run_tests.ps1`) only when the owner asks. They must pass and the Godot output must show no script errors. Say which tests ran, and say plainly that a headless scene load or a unit test is not the same as playing the game.

NUnit tests cannot call Godot types that need a running engine (for example `GD.PrintErr`); code under test takes a logger or avoids them.
