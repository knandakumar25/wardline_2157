# Epic Online Services (EOS)

Status (2026-12-20): **game side and the Epic SDK adapter are written and compile; nothing has been tried against Epic's servers.** Saves stay local. No sign-in screen, no cloud saves, no leaderboard, no presence.

## What exists

| Piece | Where | Notes |
|---|---|---|
| Rules for the 13 approved achievements and 6 stats | `scripts/managers/achievement_rules.gd` | Pure logic. Tested in `tests/test_achievements.gd`. |
| Event entry points and local file | `scripts/managers/achievements.gd` (autoload `Achievements`) | Counts locally to `user://saves/local/achievements.json` even with no EOS. Does not read or write that file in headless runs. |
| EOS service node (C#) | `scripts/eos/EosService.cs` | One silent connection attempt (30 s timeout), queue while offline, flush when connected. Never throws; failures are one log line. |
| Epic SDK adapter (C#) | `scripts/eos/EosSdkBackend.cs`, `StatLedger.cs` | Compiled only when the SDK is in `scripts/eos/sdk/` (git-ignored; Epic's licence does not allow redistribution). Device ID login, unlock, stat ingest. **Unverified against Epic.** |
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

## Setting up the real connection (owner)

1. The SDK is in place: `scripts/eos/sdk/Source` (C# source) and `scripts/eos/sdk/bin/EOSSDK-Win64-Shipping.dll` (from `EOS-SDK-CSharp-61511980-Release-v1.20.1.3`, Windows 64-bit only). `AxiomForce.csproj` builds it in and defines `EOS_SDK` whenever that folder exists. For an exported game the DLL must sit next to the executable; `export.ps1` does not copy it yet.
2. In the Epic Developer Portal create the 13 achievements and 6 stats above. Define every stat with **SUM** aggregation: the adapter sends only the increase since the last accepted send (`StatLedger`, remembered in `user://eos_stats_sent.json`).
3. Create `eos_config.json` in the game's user-data folder (`%APPDATA%\Godot\app_userdata\Wardline 2157\`) or in `scripts/eos/sdk/`. It is git-ignored; never commit it. Keys: `product_id`, `sandbox_id`, `deployment_id`, `client_id`, `client_secret`. Use a client policy with only Connect, Achievements and Stats allowed.
4. Build (`dotnet build AxiomForce.sln`), run the game windowed (headless runs skip EOS), and watch the log for `EOS:` lines.

## Verified and not verified

- Verified: the SDK source compiles into the game; `StatLedger` and `EosQueue` by NUnit (11 tests); loading `EosService` in Godot with no `eos_config.json` logs "playing offline" and keeps unlocks queued.
- Not verified: the native DLL load, Device ID login, unlock and stat calls (they need your ids and a network). Expect to fix small things on first contact, for example the Connect login or user-creation results.

Not included, by owner decision: cloud saves, upload prompts, leaderboard, scores, presence, Epic account login. The older implementation is in commit `d7a613ca`.
