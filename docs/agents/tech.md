# Technology and commands

- Godot 4.8 (the standard or mono build). The game is GDScript; there is no C# in the project. `project.godot` records the feature level (4.7); the editor in use is `C:\Users\karthiknk21\Epic Games\GodotEngine\`. Rendering is 2D.
- All game code in `scripts/` is GDScript (converted from C# on 2026-12-20; the last C# tree is in git history before that commit). The C# project files and the addons' C# wrappers were removed on 2026-12-21.
- Saves: one local, signed JSON file, `user://saves/local/saves.json` (`scripts/managers/local_save_store.gd`), with the previous write kept as `.bak`. Sign-in is optional; signed-in players' saves are also copied to EOS Player Data Storage (`scripts/managers/cloud_sync.gd`).
- The earlier engine port was dropped on 2026-12-19. Its last tree is commit `d7a613ca`; read a file from it with `git show d7a613ca:<path>`.

Run from this repository's root (PowerShell). `$G` is the Godot console executable named above.

```powershell
& $G --headless --path . --import                    # import assets (fonts need a window: run without --headless if fonts fail)
& $G --headless --path . res://scenes/<scene>.tscn --quit-after 150                   # smoke-load one scene
& $G --headless --language en --path . -s addons/gdUnit4/bin/GdUnitCmdTool.gd --add res://tests/<file>.gd --ignoreHeadlessMode   # GDScript tests (GdUnit4); --language en because the game follows the OS language
```

Run only the tests the change affects; the full run (`run_tests.ps1`) only when the owner asks. They must pass and the Godot output must show no script errors. Say which tests ran, and say plainly that a headless scene load or a unit test is not the same as playing the game.

Game-rule tests are GdUnit4 suites in `tests/` (`test_*.gd`) and `tests/ported/` (ported from the old NUnit project; they extend `tests/support/nunit_suite.gd`). Tools: `tools/convert/` holds the C# to GDScript translator (`cs2gd.py`) and the NUnit to GdUnit4 translator (`nunit2gd.py`); both need C# sources to read and are kept for the record.
