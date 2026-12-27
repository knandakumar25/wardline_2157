# Product

- 2D cyber-action platformer set in Los Angeles in 2157: a 12-mission, 3-act campaign and six operatives unlocked through the story.
- Finishing Mission 1 opens a top-down open world. In Los Angeles only Little Tokyo and Concrete Wards have playable quests and combat. Ten more places are reached from the Skyport: six cities opened by operatives, and Rio de Janeiro, Reykjavik, Sydney and the Xelthara Mothership once Mission 12 is cleared.
- Optional Google or Amazon sign-in through EOS on Windows, macOS and Linux (Settings, Account; added 2026-12-23, tried on one Windows computer; a second computer not tried). Saves are local, in `user://saves/local/saves.json` under Godot's user-data folder (`%APPDATA%\Godot\app_userdata\Wardline 2157\` on Windows). Signed-in players' saves are also kept in EOS Player Data Storage (`scripts/managers/CloudSync.cs`, added 2026-12-23; upload and read-back tried on one computer). The account panel can delete the account (added 2026-12-23; the Epic player record is then removed by hand in the developer portal). There is no online leaderboard. Epic Online Services gives achievements and stats through a silent Device ID login, which a signed-in account is linked to (`docs/EOS_PLAN.md`).
- Release targets (owner, 2026-12-26): itch.io, Windows, macOS, iOS, Linux and Android. Consoles are dropped. Windows includes the Steam and Epic Games Store releases. Release order: itch.io, Steam, Epic Games Store.
- Art is pixel art made with SpriteCook.
- The game is not signed off. See `docs/OPEN_ITEMS.md`.
