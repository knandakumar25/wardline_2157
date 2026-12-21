# Epic Online Services (EOS)

Status (2026-12-20): **the game side is built; the Epic SDK adapter is not.** Saves stay local. No sign-in screen, no cloud saves, no leaderboard, no presence.

## What exists

| Piece | Where | Notes |
|---|---|---|
| Rules for the 13 approved achievements and 6 stats | `scripts/managers/achievement_rules.gd` | Pure logic. Tested in `tests/test_achievements.gd`. |
| Event entry points and local file | `scripts/managers/achievements.gd` (autoload `Achievements`) | Counts locally to `user://saves/local/achievements.json` even with no EOS. Does not read or write that file in headless runs. |
| EOS service node (C#) | `scripts/eos/EosService.cs` | One silent connection attempt (30 s timeout), queue while offline, flush when connected. Never throws; failures are one log line. |
| Queue and backend interface (C#, no Godot types) | `scripts/eos/EosQueue.cs`, `IEosBackend.cs`, `OfflineEosBackend.cs` | Tested by NUnit in `tests/AxiomForce.EosTests` (7 tests). |

`Achievements` creates `EosService` only when the C# build exists (`.godot/mono/temp/bin/Debug/AxiomForce.dll`) and the run is not headless. Otherwise it logs one line and carries on.

## Game hooks

- Parry and dash: `scripts/actors/cyber_shogun.gd` (parry counts any deflect; only Mirage Blade's dashes count). `run_started` resets the damage flag when a player spawns; `player_damaged` fires when a hit gets through.
- Bosses: `boss_defeated` in `cyber_boss_mech_2d.gd`, `glide_boss.gd`, `hover_boss.gd`, identified by script class name.
- First blood: a defeated Palace sentry (Mission 1) or any Wildfire encounter member. Mission 1 has no encounters, so "first combat encounter in Mission 1" became "first enemy defeated". Say if you want it narrower.
- Mission clears, squad size, cities and the act markers: `CampaignSettlement.save`, in real play only (calls that pass their own store, as tests do, are not counted).

## IDs to create in the EOS portal (owner)

Achievements: `first_blood`, `act_1_clear`, `act_2_clear`, `act_3_clear`, `vanguard_x_down`, `all_bosses`, `squad_complete`, `open_world`, `skyport_open`, `far_cities`, `flawless_mission`, `parry_master`, `mirage_blade_dash`.
Stats (total, keep the highest): `missions_cleared`, `bosses_defeated`, `operatives_unlocked`, `cities_unlocked`, `parries_landed`, `total_playtime_seconds`.

## Still to do (needs the owner)

1. Install Epic's C# SDK (the .NET `Epic.OnlineServices` package plus its native library for each platform) and the product, sandbox, deployment and client ids from the Epic Developer Portal, with a client policy that has every feature off except what Connect and Achievements need. No credentials go in the repository.
2. Write `scripts/eos/EosSdkBackend.cs` (guarded by an `EOS_SDK` define) implementing `IEosBackend`: Device ID login as in `git show d7a613ca:AxiomForce/Assets/AxiomForce/Scripts/Eos/EosDeviceLogin.cs` (create device id, then Connect login with `DeviceidAccessToken`, creating the user when the result is `InvalidUser`), `UnlockAchievements`, `IngestStat`, and the platform tick. Call `EosService.UseBackend(...)` before `Start`. I did not write it because I cannot compile or test it without the SDK, and an unverified adapter is worse than none.
3. Test against the real service: connection, unlock, offline then online, and the stat totals.

Not included, by owner decision: cloud saves, upload prompts, leaderboard, scores, presence, Epic account login. The older implementation is in commit `cd8aaaa9`.
