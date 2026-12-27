# Wardline 2157

A 2D cyber-action platformer with a twelve-mission campaign and a top-down open world, built in Godot 4.8 (C#).

The [Wardline 2157 soundtrack](docs/WARDLINE_SOUNDTRACK.md) ships 21 instrumentals, including a dedicated gameplay loop for each campaign mission. Continue after the final results to view the skippable campaign credits. The soundtrack record lists the cue assignments, local listening playlists, and 14 passing focused old-engine checks.

## Language

The game starts in the operating system's language if it is one of its 17, and in English otherwise. A language picked in Settings is saved and used from then on. To try one: run Godot with `--language ja`.

## Layout

| Folder | What it holds |
|---|---|
| `scripts/` | C#: actors, gameplay, managers, menus, UI, the open world and its cities. |
| `scenes/` | Menus, the twelve missions and operation levels, cutscenes, UI and world scenes. |
| `assets/` | Art, audio, fonts, translations and the Wardline score. |
| `addons/` | Godot plugins (`godot_ai` 4.6.4, `gdUnit4`, `phantom_camera` and others). |
| `tests/` | C# tests (`rules/`, `scenes/`). |
| `tools/` | Art, audio, cutscene and screenshot scripts. |
| `docs/` | Open items, draw order, art list, translation sources and `PORT_BACK_TO_GODOT.md`. |
| `reference/screenshots/` | Pictures of how each screen should look. Local only, not in Git: keep a backup. |

The last tree of the earlier engine port is commit `d7a613ca` in the Git history.

### Language

The game scripts are C# (ported back from GDScript; the GDScript was deleted on 2026-12-25). Epic Online Services (achievements, stats, optional sign-in and cloud saves) runs on Epic's EOS C# SDK; see `docs/EOS_PLAN.md`.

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
- Release targets: itch.io, Windows, macOS, iOS, Linux and Android, with Steam and the Epic Games Store for Windows (no consoles). Xbox and PlayStation controllers show their own button images; Nintendo controllers are rejected: their input is ignored (not yet tried with a real one). Only Windows is set up for export; Epic features run on Windows and, untested, on Android.
- 3D prototype: `scenes/prototype3d/street.tscn`, one street with Kenney CC0 models and an angled overhead camera; walk, run, dodge and a sword attack on a practice robot. Run it with the Godot console executable: `& $G --path . res://scenes/prototype3d/street.tscn`. It is not part of the campaign.
- 3D Mission 1: the campaign's Mission 1 is now `scenes/prototype3d/mission1.tscn`, a 3D street with chasing and shooting sentries, parry (Q or left shoulder), health and shield, checkpoints, a shielded beacon, the Data-Blade, extraction, the Tokyo cutscene and the usual results save. The campaign now opens 3D scenes for all twelve missions; the 2D level scenes remain in the repository, and the open world and city operations are still 2D. It has touch controls (joystick, Attack, Dodge, Parry, Run, Pause) and text in all 17 languages; the new strings are unreviewed. It plays the same recorded lines as the 2D mission, uses the same pause menu (resume, restart, level selection, main menu) and ends in an industrial quarter.
- 3D Mission 2: `scenes/prototype3d/mission2.tscn` has the 2D mission's arrival cinematic, sentry groups and three-shot gunners, Oceanus and Apex Titan joining with Tidal Torrent and Tectonic Slam, squad swapping (Tab, pad Y or the touch Squad button), fires, rubble walls, three scanner spires, artillery, the siege battery, three civilian rescues, extraction, the aftermath cutscene and results. The 2D moving platforms and climbing have no counterpart, and building, fire and barrier art is plain. Not played through by hand. Both 3D missions share `scripts/prototype3d/Mission3D.cs`.
- 3D Mission 3: `scenes/prototype3d/mission3.tscn` has the three shipments, two uplinks, couplers and relay reinforcements, Aura Phoenicia (Harmonic Pulse) and Mirage Blade (Phase Blink) joining, sonic locks, laser curtains only Phase Blink can cross, the cutscenes and results. The 2D tower climb, drops and service decks have no counterpart. Not played through by hand.
- 3D Mission 4: `scenes/prototype3d/mission4.tscn` has the fortress controls, Surya Prime joining with Solar Bulwark and both protected crossings, heat vents, the gun deck, the curtains, the three-phase Voss boss with its pylons, the border crossing and the Act I results. The climbs to the gun deck have no counterpart, and the 2D place-name labels are not shown. Not played through by hand.
- 3D Mission 5: `scenes/prototype3d/mission5.tscn` has the registry scanners, the Mirage blink, the three ability barriers, the record and command consoles, all seventeen sentry groups with the three-wave defence, the civilians and the exit. The 2D galleries and catwalks have no counterpart. Not played through by hand.
- 3D Mission 6: `scenes/prototype3d/mission6.tscn` has both gene pods, the coolant jets, the Slam, Douse, Resonate, Blink and Bulwark obstacles, fifteen sentry pairs with the vault defence, the terminal and the lift. The heat vent is narrower than in 2D. Not played through by hand.
- 3D Missions 7 to 12: `scenes/prototype3d/mission7.tscn` to `mission12.tscn` share `scripts/prototype3d/LaterStreet.cs`, with layout data in `LaterMissions.cs`: ability barriers, laser grid, heat vent, sentry pairs, the three-phase boss with its backup waves, terminals, exit and each mission's ending cutscene. Every boss fights the same way (volleys), so the 2D signature attacks are missing. Not played through by hand.
- 3D city operations: all 16 open from the world as `scenes/prototype3d/operations/*.tscn`, built by `scripts/prototype3d/OperationStreet.cs` from the table in `StreetOperations.cs`: sentries, lasers, surge plates, checkpoints, the beacon, its gate, the exit and the save panel (`scripts/gameplay/OperationResults.cs`, shared with 2D). The 2D platforms, ferries and drops have no counterpart. The 2D scenes are kept. Not played by hand.
- 3D open world: `scripts/world/WorldView3D.cs` draws every city in 3D (roads, water, rail, buildings, place names, the hero, bike and drones). The 2D scene underneath still runs movement, collision, quests, combat and saving, so the rules are unchanged. Interiors, weather and district eras have no new 3D look. Not played by hand.
- 3D open world detail: landmark shapes by kind, safehouse doorways, roadside furniture (no collision), rain/fog/storm, kerb colour by district era; the covered 2D picture is not drawn. Menus have 3D sets (`Cutscene3D.Backdrop`) and the squad roster previews the 3D model.
- Outdoors (`scripts/prototype3d/Nature.cs`): sky with sun, moon, stars and clouds (seen in cutscenes and menus; the play cameras look down), water, cloud shadows, rain, and Kenney Nature Kit plants (CC0, `assets/3d/kenney/nature`). Plants have no collision. The downloaded Kenney packs are kept in the git-ignored `thirdparty/kenney_zips/`.
- Each city has its own 3D landscape (`WorldView3D.Landscape`).
- 3D story screens: the deployment film plays `scripts/prototype3d/DeploymentStage3D.cs` (same clock, narration and subtitles); the Act II end screen, Act III start screen and credits have a 3D set behind their text (`Cutscene3D.Backdrop`). Not watched end to end by hand.
- 3D boss fights (Missions 4 and 7 to 12): a defeat keeps the phases already beaten.
- Play-testing shortcut (debug builds): add `-- --boss` when launching `mission1.tscn` (starts before the beacon), `mission4.tscn` or `mission7.tscn` to `mission12.tscn` to start at the boss with everything before it done.
- 3D mission controller buttons: left stick or D-pad move, stick click run, X or B attack, A or RB dodge, LB parry or ability (Oceanus's also fires a 16 m water bolt), Y squad, Start pause. There is no jump.
- Title images: `python tools/art/render_titles.py <plate.png>` rewrites `assets/images/axiom_force_title_2d*.png`. Many other scripts under `tools/` still point at the old Unity folder and need their paths fixed before use.
- Android startup library: `python -I tools/build_eos_android_plugin.py` builds `addons/eos_android/bin/eos-startup.aar` (needs JDK 17, Android platform 36, build-tools 36.1.0 and Epic's SDK; it does not export the game). The `eos_android` editor plugin adds it to Android exports. On Android the game uses the silent device login (achievements and stats); account sign-in and cloud saves stay Windows-only. No Android export or device has been tried.
- The test runner lives in `addons/gdUnit4/bin/`; `.gitignore` makes an exception for it so clones include it.

## Side missions

After Mission 1, the mission select screen has a **Side missions** button. It lists optional levels outside the 12-mission story: four in Los Angeles (Reservoir Sluice Defense, Storm Observatory Raid, Palace Vault Reclamation, Solar Substation Purge) plus the operations already in the other places, including a second one in Beirut and on the Xelthara Mothership. A level appears once its place is open and has been visited. The first clear pays Sparks and repeats pay a few credits. The same levels also start from terminals in the open world. None of this changes campaign progress. Each operation is "destroy the beacon, open the gate, reach the exit"; the beacon takes sword hits, and the objective line shows each stage. One level (The Cedar Depot) was played to the beacon with real key input on 2026-12-19; the other levels and the exit were not hand-played.

## Export

Opt-in and only on the owner's instruction. Windows is the only export target (the Linux, Android, macOS and iOS targets were removed on 2026-12-18): run `export.ps1 -Target windows` (Godot preset "Windows Desktop").

Each preset's `exclude_filter` leaves `reference/`, `tests/`, `tools/`, `reports/`, `docs/`, `graphify-out/`, `android/`, `spritecook-assets.json` and the development add-ons out of the build. `gohud` and `phantom_camera` are used by the game and stay in. A new development folder or add-on must be added to the filter. This has not yet been checked with a real export.

`THIRD_PARTY_NOTICES.txt` holds the licence notices for Godot, the EOS SDK, gohud, Phantom Camera and the fonts. `export.ps1` copies it beside the executable; upload it with the game. After upgrading Godot, a shipped add-on or a font, build and regenerate it: `& $G --headless --path . -s res://tools/licences/MakeNotices.cs`.

## Website

https://wardline-2157-web.vercel.app. Its code is in the sibling folder `../wardline_2157_web` (private repo), not in this one.

The site also has an FAQ, a support form backed by AWS and a Google Gemini chatbot that answers from the FAQ.

## Status

The game has not been signed off. See [docs/OPEN_ITEMS.md](docs/OPEN_ITEMS.md).

The open world also has Rio de Janeiro, Reykjavik, Sydney and the Xelthara Mothership, reached from the Skyport once Mission 12 is cleared. They are untested by hand. See [docs/OPEN_WORLD_EXPANSION.md](docs/OPEN_WORLD_EXPANSION.md).

Achievement icons for the Epic portal: `store/eos_achievements/` (`python tools/art/make_eos_icons.py`).

## 3D cutscenes and fighting styles

Campaign story cutscenes play on 3D sets (`scripts/prototype3d/Cutscene3D.cs`) with the existing voice and subtitles.

Each operative fights differently in the 3D missions:

| Operative | Attack | Ability |
|---|---|---|
| Kaito | Sword | Parry |
| Surya | Long spear thrust | Bulwark, plus a burn around them |
| Oceanus | Sword | Water bolt |
| Titan | Slow blow all around | Slam with a damaging shockwave |
| Aura | Wide sound wave | Pulse that pushes enemies away |
| Mirage | Two fast blades | Blink that cuts what it passes |
