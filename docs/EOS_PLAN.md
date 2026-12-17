# EOS

Status: **silent login only, saves stay local** (owner, 2026-12-16).

- `Scripts/Runtime/EpicConnection.cs` waits for the local saves to load, then runs one sign-in attempt with a 30 s timeout. Tests and headless runs never start it.
- `Scripts/Eos/EosDeviceLogin.cs` does the Device ID login. Its assembly exists only with the plugin installed, and it registers only if the config file exists.
- Not included, by owner decision: cloud saves, upload prompts, cloud deletion, leaderboard, scores, presence, Epic account login.
- Still to do: recreate `Assets/StreamingAssets/EOS/` from the Epic Developer Portal with a custom client policy that has every feature off (Connect has only two trusted-server actions, which the game does not use) and User required ticked, then verify a real build. A real Device ID login in Editor Play Mode was verified on 2026-12-17. The privacy policy must mention the Epic Device ID.
- The older implementation, including cloud sync, is in commit `cd8aaaa9` (`git show cd8aaaa9:<path>`).
