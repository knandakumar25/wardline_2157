# Epic Online Services (EOS)

Status (2026-12-21): **wired up in GDScript; nothing has been tried against Epic's servers.** Saves stay local. No sign-in screen, no cloud saves, no leaderboard, no presence.

## Pieces

| Piece | Where |
|---|---|
| EOSG plugin 3.1.0 (3ddelano, MIT, GDExtension) | `addons/epic-online-services-godot/`. Its `bin/` is git-ignored (Epic's SDK may not be redistributed); download the plugin's release again after a fresh clone, or the game's scripts that load it will error. Its C# wrappers were deleted. |
| Connection: silent Device ID login, unlock, stat ingest | `scripts/managers/eos_backend.gd` |
| Rules for 13 achievements and 6 stats | `scripts/managers/achievement_rules.gd` |
| Events, local file, queue | `scripts/managers/achievements.gd` (autoload `GameAchievements`; `user://saves/local/achievements.json`). EOS is not started in headless runs. |
| Tests | `tests/test_achievements.gd` (fake backend) |

## Owner setup

1. In the Epic Developer Portal create the achievements `first_blood`, `act_1_clear`, `act_2_clear`, `act_3_clear`, `vanguard_x_down`, `all_bosses`, `squad_complete`, `open_world`, `skyport_open`, `far_cities`, `flawless_mission`, `parry_master`, `mirage_blade_dash`, and the stats `missions_cleared`, `bosses_defeated`, `operatives_unlocked`, `cities_unlocked`, `parries_landed`, `total_playtime_seconds`. Every stat must use **SUM** aggregation (the game sends only increases). Use a **Custom** client policy (the owner's is `GamePlayers`) with only these actions on: Achievements `findAchievementDefinitions`, `findAchievementsForLocalUser`, `readAchievementDefinition`, `unlockAchievementForLocalUser`; Stats `findStats`, `readStat`, `findStatsForLocalUser`, `ingestForLocalUser`. Leave every `...ForAnyUser` action and Connect off. The "GameClient w/ Unlock Achievements" preset lacks the stats ingest action (stat uploads failed with `ClientPolicyMissingAction`). Create achievements as "without stat".
2. Create `eos_config.cfg` in the project root (git-ignored, and packed into Windows and Android exports by their `include_filter`):

   ```ini
   [eos]
   product_id="..."
   sandbox_id="..."
   deployment_id="..."
   client_id="..."
   client_secret="..."
   ```

   Do **not** type these into Project Settings > `eosg/credentials`: `project.godot` is committed to a public repository. The client secret ships inside the exported game, so the client policy above matters: anyone who extracts the secret can only act as a new device, on its own achievements and stats. If the secret leaks, create a new client in the portal and ship the new secret.

Verified against Epic on 2026-12-21: login, stats upload, `first_blood` unlock, read-back of progress, and all 13 achievement ids match the portal. The other 12 unlocks have not been played through.
3. Run the game in a window and watch the output for `EOS:` and `HAuth` lines.

Achievement icons (locked and unlocked, 512x512) are in `store/eos_achievements/`, named by achievement ID; redraw with `python tools/art/make_eos_icons.py`.

## Notes

- Android: the plugin requires **Use Gradle Build** in the Android export preset and a minimum SDK it states in the export dialog. EOS sends a device identifier to Epic, so declare it in the Play Store data safety form.
- Headless tests while the editor is open: the editor locks the plugin's temporary library copy and a second Godot cannot load the plugin. Close the editor first.
- First blood means the first enemy defeated (Mission 1 has no encounters).
