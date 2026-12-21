# Technology and commands

- Godot 4.8 (mono build). The game is GDScript; the only C# allowed in `scripts/` is the Epic Online Services island in `scripts/eos/` (Epic's SDK has no GDScript binding). The island builds with or without Epic's SDK (git-ignored in `scripts/eos/sdk/`); the SDK adapter is untested against Epic (`docs/EOS_PLAN.md`). `project.godot` records the feature level (4.7); the editor in use is `C:\Users\karthiknk21\Desktop\Godot_v4.8-stable_mono_win64\`. Rendering is 2D.
- All game code in `scripts/` is GDScript (converted from C# on 2026-12-20; the last C# tree is in git history before that commit). `AxiomForce.csproj` and `AxiomForce.sln` stay for the EOS island and the C# addons.
- Saves: one local, signed JSON file, `user://saves/local/saves.json` (`scripts/managers/local_save_store.gd`), with the previous write kept as `.bak`. No sign-in, no network.
- The earlier engine port was dropped on 2026-12-19. Its last tree is commit `d7a613ca`; read a file from it with `git show d7a613ca:<path>`.

Run from this repository's root (PowerShell). `$G` is the Godot console executable named above.

```powershell
dotnet build AxiomForce.sln                          # only needed for the EOS island and the C# addons; GDScript needs no build
& $G --headless --path . --import                    # import assets (fonts need a window: run without --headless if fonts fail)
& $G --headless --path . res://scenes/<scene>.tscn --quit-after 150                   # smoke-load one scene
& $G --headless --path . -s addons/gdUnit4/bin/GdUnitCmdTool.gd --add res://tests/<file>.gd --ignoreHeadlessMode   # GDScript tests (GdUnit4)
```

Run only the tests the change affects; the full run (`run_tests.ps1`) only when the owner asks. They must pass and the Godot output must show no script errors. Say which tests ran, and say plainly that a headless scene load or a unit test is not the same as playing the game.

Game-rule tests are GdUnit4 suites in `tests/` (`test_*.gd`) and `tests/ported/` (ported from the old NUnit project; they extend `tests/support/nunit_suite.gd`). NUnit is used only for the Epic Online Services island: `dotnet test tests/AxiomForce.EosTests` (set `$env:DOTNET_ROLL_FORWARD = "Major"` if only .NET 11 is installed). The island is in `scripts/eos/`; see `docs/EOS_PLAN.md`. Tools: `tools/convert/` holds the C# to GDScript translator (`cs2gd.py`) and the NUnit to GdUnit4 translator (`nunit2gd.py`); both need C# sources to read and are kept for the record.
