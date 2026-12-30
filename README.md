# Wardline 2157

A 3D cyber-action game with a twelve-mission campaign and an open world, built in Godot 4.8 (C#).

The [Wardline 2157 soundtrack](docs/WARDLINE_SOUNDTRACK.md) ships 21 instrumentals, including a dedicated gameplay loop for each campaign mission. Continue after the final results to view the skippable campaign credits. The soundtrack record lists the cue assignments, local listening playlists, and 14 passing focused old-engine checks.

## Layout

| Folder | What it holds |
|---|---|
| `scripts/` | C#: actors, gameplay, managers, menus, UI, the open world and its cities. |
| `scenes/` | Menus, the twelve missions and operation levels, cutscenes, UI and world scenes. |
| `assets/` | Art, audio, fonts, the text table and the Wardline score. |
| `addons/` | Godot plugins (`godot_ai` 4.6.4, `gdUnit4`, `phantom_camera` and others). |
| `tests/` | C# tests (`rules/`, `scenes/`). |
| `tools/` | Art, audio, cutscene and screenshot scripts. |
| `docs/` | Open items, draw order, art list and `PORT_BACK_TO_GODOT.md`. |
| `reference/screenshots/` | Pictures of how each screen should look. Local only, not in Git: keep a backup. |

The last tree of the earlier engine port is commit `d7a613ca` in the Git history.

### Language

The game scripts are C# (ported back from GDScript; the GDScript was deleted on 2026-12-25). Epic Online Services (achievements, stats, optional sign-in and cloud saves) runs on Epic's EOS C# SDK; see `docs/EOS_PLAN.md`.

Online co-op (debug builds only) has quick messages and typed chat: T or the right stick button opens the menu, Enter types. Chat is only for players who say they are 18 or older. Push-to-talk voice (V or the on-screen button) is off until turned on; each clip is checked for abuse on the speaker's computer before Epic carries it. Voice needs the Epic client policy actions Lobbies `connect` and Voice `createLobbyConference`, and the speech model: `python -I tools/setup_voice_model.py <vosk-model-small-en-us-0.15.zip>`. Safety rules, limits and open legal points: `docs/ONLINE_CHAT_SAFETY.md`.

## The game in 3D

Everything you play is 3D, using Kenney's CC0 models (`assets/3d/kenney/`). The open world is seen from above, and missions from an angled overhead camera. There is no jumping.

| Part | Where | Notes |
|---|---|---|
| Missions 1 to 12 | `scenes/prototype3d/mission1.tscn` to `mission12.tscn` | Built on `scripts/prototype3d/Mission3D.cs`; Missions 7 to 12 share `LaterStreet.cs`, and their bosses all fight with volleys. A defeat keeps the boss phases already beaten. |
| City operations (side missions) | `scenes/prototype3d/operations/` | 16 levels built by `OperationStreet.cs`. |
| Open world | `scripts/world/WorldView3D.cs` | Draws every city, each with its own landscape. The 2D scene underneath still runs movement, collision, quests, combat and saving. |
| Cutscenes, film, act screens, credits, menus | `scripts/prototype3d/Cutscene3D.cs`, `DeploymentStage3D.cs` | |
| Sky, water, plants, rain | `scripts/prototype3d/Nature.cs` | The sky shows in cutscenes and menus only. Plants have no collision. |

The map, on-screen text, results panels and the story-intro portrait are still flat 2D. The old 2D level scenes remain in the repository but the campaign no longer opens them. `scenes/prototype3d/street.tscn` is the first prototype and is not part of the campaign. The downloaded Kenney packs are kept in the git-ignored `thirdparty/kenney_zips/`.

**Known gaps (not played through by hand):** the 2D platforming, climbs and ferries have no 3D counterpart. Achievements count parries, Mirage Blade's dodge rolls, damage and boss defeats in the 3D missions. Frame rate has not been measured.

In debug builds, add `-- --boss` when launching `mission1.tscn`, `mission4.tscn` or `mission7.tscn` to `mission12.tscn` to start at the boss.

## Run

- Needs the Godot 4.8 .NET (mono) build and a .NET SDK.
- Download Epic's EOS C# SDK 1.20.1.3, run `python -I tools/setup_eos_sdk.py <zip>`, then `dotnet build "Wardline 2157.sln"`. Open the folder in Godot and run the project (main scene is the main menu).
- Use the D-pad or arrow keys to move through the main menu.

## Saves

- Signing in is optional and the game needs no connection. A guest's saves never leave the computer.
- Saves are one signed JSON file, `user://saves/local/saves.json` (`%APPDATA%\Godot\app_userdata\Wardline 2157\` on Windows). The previous write is kept as `saves.json.bak`; a damaged or edited file is set aside as `.corrupt`.
- Saves from the earlier engine port are not imported.
- Saved games can be deleted one at a time or all at once from Continue on the main menu.

Signing in with Google or Amazon is optional (Windows, Settings, Account). It ties achievements to the account and keeps campaigns, settings and progression in EOS Player Data Storage (cloud saves). It needs `[google]`, `[amazon]` and an `[eos] encryption_key` in `eos_config.cfg`; never change that key once players have saves. The saves are compared at start, about every 30 seconds after a change, every 5 minutes otherwise, and when the account panel opens; they are only replaced while a menu is open. If both the cloud and the computer changed, the player chooses. The replaced copy is kept in `saves/local/` (`saves.json.before-cloud` or `cloud-replaced.json`). Upload and read-back have been tried on one computer; download to a second computer and the conflict choice have only been tested with a fake cloud. The account panel also asks for the account to be deleted (after signing in again) and links the privacy policy; nothing is deleted until the developer does it, using the website's admin page and Epic's Developer Portal. The steps are in the `delete-player-account` skill (`.claude/skills/` and `.agents/skills/`). See `docs/EOS_PLAN.md`. A Google or Amazon sign-in also reports the player to the website's AWS API (`[email] api` in `eos_config.cfg`), with the email address; one who has not yet given a username, phone number and country is sent to the website to do so.

Email sign-in (test, 2026-12-24): a third button for the game's own accounts, kept by the website's AWS stack (no Cognito). The game opens the website, you sign in there, and the browser returns a one-time code to `localhost:8765`; `eos_config.cfg` names the addresses in `[email]` (`page`, `api`). A sign-in from the game worked on one computer on 2026-12-24. Not released.

## Test

- C# tests (`tests/rules/`, `tests/scenes/`): set `GODOT_BIN` to the .NET console executable, then `dotnet test "Wardline 2157.csproj" --settings .runsettings`. Release builds leave them and the C# developer tools in `tools/` out. All tests are C#; `run_tests.ps1` runs them all.
- GitHub check (`.github/workflows/check.yml`): compiles and tests on Windows, macOS and Linux, only when started by hand (Actions > Check > Run workflow). It does not export. Its one-time setup for Epic's SDK is described at the top of the file. First run (2026-12-27): Linux passed 1,263 of 1,265 tests; macOS ran only 2 tests, so its pass does not count; Windows stopped while unpacking Godot (since fixed, not rerun).
- Release targets: itch.io, Windows, macOS, iOS, Linux and Android, with Steam and the Epic Games Store for Windows (no consoles). Xbox and PlayStation controllers show their own button images; Nintendo controllers are rejected: their input is ignored (not yet tried with a real one). Export presets exist for all five systems (no export has been run); Epic's achievements and stats are built for all five but have only run on Windows.
- The game's version is `config/version` in `project.godot` (now 0.1.0); the main menu and game home show it. Raise it before each release. The game has no updater of its own; Steam and Epic deliver updates to their copies.
- Controls in the 3D missions: WASD move, Shift run, F or left click attack, Q parry or ability, R special move, Space dodge, Tab change operative, Escape pause. left stick or D-pad move, stick click run, X or B attack, A or RB dodge, LB parry or ability (Oceanus's also fires a 16 m water bolt), right trigger special move, Y squad, Start pause. There is no jump.
- Many other scripts under `tools/` still point at the old Unity folder and need their paths fixed before use.
- Android startup library: `python -I tools/build_eos_android_plugin.py` builds `addons/eos_android/bin/eos-startup.aar` (needs JDK 17, Android platform 36, build-tools 36.1.0 and Epic's SDK; it does not export the game). The `eos_android` editor plugin adds it to Android exports. On Android the game uses the silent device login (achievements and stats); account sign-in and cloud saves are on Windows, macOS and Linux only (tried on Windows only). No Android export or device has been tried.
- The test runner lives in `addons/gdUnit4/bin/`; `.gitignore` makes an exception for it so clones include it.

## Side missions

After Mission 1, the mission select screen has a **Side missions** button. It lists optional levels outside the 12-mission story: four in Los Angeles (Reservoir Sluice Defense, Storm Observatory Raid, Palace Vault Reclamation, Solar Substation Purge) plus the operations already in the other places, including a second one in Beirut and on the Xelthara Mothership. A level appears once its place is open and has been visited. The first clear pays Sparks and repeats pay a few credits. The same levels also start from terminals in the open world. None of this changes campaign progress. Each operation is "destroy the beacon, open the gate, reach the exit"; the beacon takes sword hits, and the objective line shows each stage. One level (The Cedar Depot) was played to the beacon with real key input on 2026-12-19; the other levels and the exit were not hand-played.

## Export

Opt-in and only on the owner's instruction: `export.ps1 -Target windows|linux|macos|ios` writes to `build/<target>/`. Windows, Linux and macOS can be exported from Windows; a macOS release still needs signing and notarizing on a Mac. iOS can only be exported on a Mac, after a bundle identifier and signing are set. Android is not handled by the script. No export has been run.

Each preset's `exclude_filter` leaves `reference/`, `tests/`, `tools/`, `reports/`, `docs/`, `graphify-out/`, `android/`, `spritecook-assets.json` and the development add-ons out of the build. `gohud` and `phantom_camera` are used by the game and stay in. A new development folder or add-on must be added to the filter. This has not yet been checked with a real export.

`THIRD_PARTY_NOTICES.txt` holds the licence notices for Godot, the EOS SDK, gohud, Phantom Camera and the fonts. `export.ps1` copies it beside the executable; upload it with the game. After upgrading Godot, a shipped add-on or a font, build and regenerate it: `& $G --headless --path . -s res://tools/licences/MakeNotices.cs`.

## Website

https://wardline-2157-web.vercel.app. Its code is in the sibling folder `../wardline_2157_web` (private repo), not in this one.

The site also has an FAQ, a support form backed by AWS and a Google Gemini chatbot that answers from the FAQ. Request limits and CloudWatch alarms for the website's AWS API are described in that repository's `aws/README.md`.

## Status

The game has not been signed off. See [docs/OPEN_ITEMS.md](docs/OPEN_ITEMS.md).

The open world also has Rio de Janeiro, Reykjavik, Sydney and the Xelthara Mothership, reached from the Skyport once Mission 12 is cleared. They are untested by hand. See [docs/OPEN_WORLD_EXPANSION.md](docs/OPEN_WORLD_EXPANSION.md).

Achievement icons for the Epic portal: `store/eos_achievements/` (`python tools/art/make_eos_icons.py`).

## 3D cutscenes and fighting styles

Campaign story cutscenes play on 3D sets (`scripts/prototype3d/Cutscene3D.cs`) with the existing voice and subtitles.

Each operative fights differently in the 3D missions:

| Operative | Attack | Ability | Special move (12 s, shared cooldown) |
|---|---|---|---|
| Kaito | Sword | Parry | Shogun's Flash: a long slashing rush |
| Surya | Long spear thrust | Bulwark, plus a burn around them | Aegis of the Sun: a solar blast and a longer shield |
| Oceanus | Sword | Water bolt | Maelstrom Vortex: drags enemies into a whirlpool |
| Titan | Slow blow all around | Slam with a damaging shockwave | Magnetic Tether: hauls enemies in |
| Aura | Wide sound wave | Pulse that pushes enemies away | Prism Reverberation: three widening pulses |
| Mirage | Two fast blades | Blink that cuts what it passes | Holographic Decoy: sentries aim at a copy |
