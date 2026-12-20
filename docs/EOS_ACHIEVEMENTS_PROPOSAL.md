# EOS achievements and stats: proposal (awaiting owner approval)

Status: proposal only. Nothing is built. Saves stay local; no cloud saves, leaderboard or presence. EOS runs through a silent Device ID connection with no sign-in screen, in C# under `scripts/eos/`.

## Achievements (13)
- `first_blood`: win the first combat encounter in Mission 1.
- Act markers instead of one achievement per mission:
  - `act_1_clear`: finish Mission 4 (Shattered Aegis).
  - `act_2_clear`: finish Mission 8 (Stratos Docks).
  - `act_3_clear`: finish Mission 12 (Judgment Day), the campaign.
- `vanguard_x_down`: defeat the Vanguard-X mech (`CyberBossMech2D`).
- `all_bosses`: defeat all seven bosses (Vanguard-X, Aero Centurion, Bastion Praetor, Ignis Colossus, Nexus Overseer, Spire Sentinel, Void Commander).
- `squad_complete`: unlock all six operatives.
- `open_world`: finish Mission 1 and enter the open world.
- `skyport_open`: reach the Skyport and open one city beyond Los Angeles.
- `far_cities`: unlock Rio de Janeiro, Reykjavik, Sydney and the Xelthara Mothership.
- `flawless_mission`: finish any mission without taking damage.
- `parry_master`: land 50 parries (Cyber Shogun).
- `mirage_blade_dash`: 100 dashes with Mirage Blade.

## Stats (reported as running totals)
- `missions_cleared` (0 to 12), `bosses_defeated`, `operatives_unlocked` (1 to 6), `cities_unlocked`, `parries_landed`, `total_playtime_seconds`.

## Open choices for the owner
- Cut or change any item above; the flawless, parry and dash items need new counters in gameplay code.
- Whether the three act markers should replace one-per-mission achievements.
- EOS portal setup (achievement and stat definitions) is the owner's; I can provide the exact IDs above once approved.
