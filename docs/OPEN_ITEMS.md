# Open items (2026-12-07)

- **Nobody has played the game by hand.** Open-world combat and quests are the least checked part.
- **Screens have not all been compared** with `reference/screenshots/`; the open world is known to look different.
  Use `tools/screenshots/compare_frames.py` or compare by eye.
- **No export has been run**, including none since the project returned to Godot (2026-12-19).
- **The move to 6000.7.0f1 raised the minimum systems** to Android 8.0 and iOS 16.
- **Store readiness is blocked:** the app's own iOS privacy manifest (`PrivacyInfo.xcprivacy`; only the EOS SDK's is present) is missing. The in-game privacy-policy link exists (Settings, Account), but the page it opens is unfinished (see the privacy policy item below).
- **Android package name, iOS bundle identifier and signing** are not set (deferred by the owner).
- **macOS signing and notarization and the iOS archive** must be done on a Mac.
- Some older behaviour checks have not been rewritten as Godot tests.
- The scripts in `tools/cutscene/` and `tools/localization/` have not been run against this folder layout.
- The NUnit port is complete (`docs/NUNIT_PORT_STATUS.md`); the only case with no equivalent is a null USB id that GDScript strings cannot hold.
- `tools/cutscene/validate_*.py` and `create_city_voice.py` still read the deleted C# overlay files and need rewriting for the GDScript ones.
- Nothing was played after the C# to GDScript switch; the tests and scene loads are headless. Hot code (player, bosses, drawing) has not been profiled.
- **Epic Online Services:** not yet tried: 12 of the 13 achievement unlocks, a second computer, the cloud-save conflict choice, a real in-game account deletion, and any exported build. Login, stats, one unlock, cloud-save upload and read-back, and Google, Amazon and email sign-in have worked on one computer (`docs/EOS_PLAN.md`).
- **Privacy policy (get back to this; checked 2026-12-25):** the website page is live with `[NAME OR BUSINESS NAME - TO BE ADDED]` and `[CONTACT EMAIL - TO BE ADDED]` still in it, and its legal reasons have not been checked by anyone qualified.
