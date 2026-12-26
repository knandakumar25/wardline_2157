# Wardline 2157

A 2D cyber-action platformer with a twelve-mission campaign and a top-down open world, built in Godot 4.8 (C# and GDScript).

The [Wardline 2157 soundtrack](docs/WARDLINE_SOUNDTRACK.md) ships 21 instrumentals, including a dedicated gameplay loop for each campaign mission. Continue after the final results to view the skippable campaign credits. The soundtrack record lists the cue assignments, local listening playlists, and 14 passing focused old-engine checks.

## Language

The game starts in the operating system's language if it is one of its 17, and in English otherwise. A language picked in Settings is saved and used from then on. To try one: run Godot with `--language ja`.

## Layout

| Folder | What it holds |
|---|---|
| `scripts/` | C# and GDScript: actors, gameplay, managers, menus, UI, the open world and its cities. |
| `scenes/` | Menus, the twelve missions and operation levels, cutscenes, UI and world scenes. |
| `assets/` | Art, audio, fonts, translations and the Wardline score. |
| `addons/` | Godot plugins (`godot_ai` 4.6.4, `gdUnit4`, `phantom_camera` and others). |
| `tests/` | GdUnit4 tests (`test_*.gd`, `ported/`). |
| `tools/` | Art, audio, cutscene and screenshot scripts. |
| `docs/` | Open items, draw order, art list, translation sources and `PORT_BACK_TO_GODOT.md`. |
| `reference/screenshots/` | Pictures of how each screen should look. Local only, not in Git: keep a backup. |

The last tree of the earlier engine port is commit `d7a613ca` in the Git history.

### C# to GDScript conversion (done 2026-12-20)

The game scripts are GDScript. The C# was deleted (last C# tree: any commit before the conversion; recover a file with `git show <commit>:<path>`). Epic Online Services (achievements, stats, optional sign-in and cloud saves) runs through the GDScript EOSG plugin; see `docs/EOS_PLAN.md`. What happened to the NUnit tests: `docs/NUNIT_PORT_STATUS.md`. Progress record: `docs/CONVERSION_TRACKER.md`.

## Run

- Needs Godot 4.8 (mono build). Open the folder in Godot and run the project (main scene is the main menu). No .NET SDK is needed: the project has no C#.
- Use the D-pad or arrow keys to move through the main menu.

## Saves

- Signing in is optional and the game needs no connection. A guest's saves never leave the computer.
- Saves are one signed JSON file, `user://saves/local/saves.json` (`%APPDATA%\Godot\app_userdata\Wardline 2157\` on Windows). The previous write is kept as `saves.json.bak`; a damaged or edited file is set aside as `.corrupt`.
- Saves from the earlier engine port are not imported.
- Saved games can be deleted one at a time or all at once from Continue on the main menu.

Signing in with Google or Amazon is optional (Windows, Settings, Account). It ties achievements to the account and keeps campaigns, settings and progression in EOS Player Data Storage (cloud saves). It needs `[google]`, `[amazon]` and an `[eos] encryption_key` in `eos_config.cfg`; never change that key once players have saves. The saves are compared at start, about every 30 seconds after a change, every 5 minutes otherwise, and when the account panel opens; they are only replaced while a menu is open. If both the cloud and the computer changed, the player chooses. The replaced copy is kept in `saves/local/` (`saves.json.before-cloud` or `cloud-replaced.json`). Upload and read-back have been tried on one computer; download to a second computer and the conflict choice have only been tested with a fake cloud. The account panel also asks for the account to be deleted (after signing in again) and links the privacy policy; nothing is deleted until the developer does it, using the website's admin page and Epic's Developer Portal. The steps are in the `delete-player-account` skill (`.claude/skills/` and `.agents/skills/`). See `docs/EOS_PLAN.md`. A Google or Amazon sign-in also reports the player to the website's AWS API (`[email] api` in `eos_config.cfg`), with the email address; one who has not yet given a username, phone number and country is sent to the website to do so.

Email sign-in (test, 2026-12-24): a third button for the game's own accounts, kept by the website's AWS stack (no Cognito). The game opens the website, you sign in there, and the browser returns a one-time code to `localhost:8765`; `eos_config.cfg` names the addresses in `[email]` (`page`, `api`). A sign-in from the game worked on one computer on 2026-12-24. Not released.

## Test

- Game rules and scenes: GdUnit4 suites in `tests/` and `tests/ported/` (command in `docs/agents/tech.md`).
- Scene and GDScript tests: `& $G --headless --path . -s addons/gdUnit4/bin/GdUnitCmdTool.gd --add res://tests/<file>.gd --ignoreHeadlessMode` (`$G` is the Godot console executable). `run_tests.ps1` runs everything.
- C# tests (`tests/rules/`, `tests/scenes/`): set `GODOT_BIN` to the .NET console executable, then `dotnet test "Wardline 2157.csproj" --settings .runsettings`. Release builds leave them out.
- The test runner lives in `addons/gdUnit4/bin/`; `.gitignore` makes an exception for it so clones include it.

## Side missions

After Mission 1, the mission select screen has a **Side missions** button. It lists optional levels outside the 12-mission story: four in Los Angeles (Reservoir Sluice Defense, Storm Observatory Raid, Palace Vault Reclamation, Solar Substation Purge) plus the operations already in the other places, including a second one in Beirut and on the Xelthara Mothership. A level appears once its place is open and has been visited. The first clear pays Sparks and repeats pay a few credits. The same levels also start from terminals in the open world. None of this changes campaign progress. Each operation is "destroy the beacon, open the gate, reach the exit"; the beacon takes sword hits, and the objective line shows each stage. One level (The Cedar Depot) was played to the beacon with real key input on 2026-12-19; the other levels and the exit were not hand-played.

## Export

Opt-in and only on the owner's instruction. Windows is the only export target (the Linux, Android, macOS and iOS targets were removed on 2026-12-18): run `export.ps1 -Target windows` (Godot preset "Windows Desktop").

Each preset's `exclude_filter` leaves `reference/`, `tests/`, `tools/`, `reports/`, `docs/`, `graphify-out/`, `android/`, `spritecook-assets.json` and the development add-ons out of the build. `gohud`, `phantom_camera` and the EOS plugin are used by the game and stay in. A new development folder or add-on must be added to the filter. This has not yet been checked with a real export.

`THIRD_PARTY_NOTICES.txt` holds the licence notices for Godot, the EOS plugin and SDK, gohud, Phantom Camera and the fonts. `export.ps1` copies it beside the executable; upload it with the game. After upgrading Godot, a shipped add-on or a font, regenerate it: `& $G --headless --path . -s res://tools/licences/make_notices.gd`.

## Website

https://wardline-2157-web.vercel.app. Its code is in the sibling folder `../wardline_2157_web` (private repo), not in this one.

The site also has an FAQ, a support form backed by AWS and a Google Gemini chatbot that answers from the FAQ.

## Status

The game has not been signed off. See [docs/OPEN_ITEMS.md](docs/OPEN_ITEMS.md).

The open world also has Rio de Janeiro, Reykjavik, Sydney and the Xelthara Mothership, reached from the Skyport once Mission 12 is cleared. They are untested by hand. See [docs/OPEN_WORLD_EXPANSION.md](docs/OPEN_WORLD_EXPANSION.md).

Achievement icons for the Epic portal: `store/eos_achievements/` (`python tools/art/make_eos_icons.py`).

## C# port (branch `csharp-port`, in progress)

The game is moving from GDScript to C#. It still runs on GDScript until the port is finished. The scenes and autoloads now run the C#, which needs the Godot .NET build and a .NET SDK. Rule tests run with `dotnet test "Wardline 2157.csproj" --settings .runsettings` (set `GODOT_BIN` to the .NET console executable); about half of the GDScript scene tests now run against the C# scripts. To build the C# assembly:

1. Use the Godot 4.8 .NET (mono) editor and a .NET SDK.
2. Download Epic's EOS C# SDK 1.20.1.3 and run `python -I tools/setup_eos_sdk.py <zip>`.
3. Run `dotnet build "Wardline 2157.sln"`.
4. To compare the ported C# with the GDScript originals, run `godot --headless --path . res://tools/port_check/port_check.tscn` (exit code 0 means they match).
