# Technology and commands

- Godot 4.8 **.NET (mono)** build and a .NET SDK. The game is C#; `project.godot` records the feature level. The console executable is `C:\Users\karthiknk21\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe`. Rendering is 2D.
- All game code in `scripts/` is C# (ported from GDScript; the GDScript was deleted on 2026-12-25). Some tests and tools are still GDScript. Epic services use Epic's EOS C# SDK, unpacked into the git-ignored `thirdparty/eos_sdk/` by `tools/setup_eos_sdk.py`.
- Saves: one local, signed JSON file, `user://saves/local/saves.json` (`scripts/managers/LocalSaveStore.cs`), with the previous write kept as `.bak`. Sign-in is optional; signed-in players' saves are also copied to EOS Player Data Storage (`scripts/managers/CloudSync.cs`).
- The earlier engine port was dropped on 2026-12-19. Its last tree is commit `d7a613ca`; read a file from it with `git show d7a613ca:<path>`.

Run from this repository's root (PowerShell). `$G` is the Godot console executable named above.

```powershell
dotnet build "Wardline 2157.sln"                        # build the C# first
& $G --headless --path . --import                    # import assets (fonts need a window: run without --headless if fonts fail)
& $G --headless --path . res://scenes/<scene>.tscn --quit-after 150                   # smoke-load one scene
& $G --headless --language en --path . -s addons/gdUnit4/bin/GdUnitCmdTool.gd --add res://tests/<file>.gd --ignoreHeadlessMode   # GDScript suites; --language en because the game follows the OS language
$env:GODOT_BIN = $G; dotnet test "Wardline 2157.csproj" --settings .runsettings --filter FullyQualifiedName~<name>   # C# tests
```

Run only the tests the change affects; the full run (`run_tests.ps1`) only when the owner asks. They must pass and the Godot output must show no script errors. Say which tests ran, and say plainly that a headless scene load or a unit test is not the same as playing the game.

C# tests are in `tests/rules/` and `tests/scenes/`. The GdUnit4 suites left in `tests/test_*.gd` also test the C# code and have not been translated. `tools/convert/` holds the old C# to GDScript translators, kept for the record.
