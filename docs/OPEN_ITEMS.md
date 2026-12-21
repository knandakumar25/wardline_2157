# Open items (2026-12-07)

- **Nobody has played the game by hand.** Open-world combat and quests are the least checked part.
- **Screens have not all been compared** with `reference/screenshots/`; the open world is known to look different.
  Use `tools/screenshots/compare_frames.py` or compare by eye.
- **No export has been run**, including none since the project returned to Godot (2026-12-19).
- **The move to 6000.7.0f1 raised the minimum systems** to Android 8.0 and iOS 16.
- **Store readiness is blocked:** the iOS privacy manifest (`PrivacyInfo.xcprivacy`) and an in-game privacy-policy
  link are missing.
- **EOS is parked** until the owner asks for it; the notes are in `docs/EOS_PLAN.md`.
- **The local EOS plugin is still on disk** (`Packages/com.playeveryware.eos/`), unused. Its settings and credentials
  (`Assets/StreamingAssets/EOS/`) were deleted on 2026-12-16.
- **Android package name, iOS bundle identifier and signing** are not set (deferred by the owner).
- **macOS signing and notarization and the iOS archive** must be done on a Mac.
- Some older behaviour checks have not been rewritten as Godot tests.
- The scripts in `tools/cutscene/` and `tools/localization/` have not been run against this folder layout.
- The NUnit port is complete (`docs/NUNIT_PORT_STATUS.md`); the only case with no equivalent is a null USB id that GDScript strings cannot hold.
- **Epic Online Services:** achievements, stats, queue, C# service and the Epic SDK adapter are written and compile (`docs/EOS_PLAN.md`). Still the owner's: portal setup (13 achievements, 6 SUM stats), `eos_config.json`, copying the DLL into exports, and a first test against the real service; nothing has reached Epic yet. First blood is "first enemy defeated" because Mission 1 has no encounters.
- `tools/cutscene/validate_*.py` and `create_city_voice.py` still read the deleted C# overlay files and need rewriting for the GDScript ones.
- Nothing was played after the C# to GDScript switch; the tests and scene loads are headless. Hot code (player, bosses, drawing) has not been profiled.
