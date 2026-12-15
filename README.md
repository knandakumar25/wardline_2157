# Wardline 2157

A 2D cyber-action platformer with a twelve-mission campaign and a top-down open world, built in Unity.

The [Wardline 2157 soundtrack](docs/WARDLINE_SOUNDTRACK.md) ships 21 instrumentals, including a dedicated gameplay loop for each campaign mission. Continue after the final results to view the skippable campaign credits. The soundtrack record lists the cue assignments, local listening playlists, and 14 passing focused Unity checks.

## Layout

| Folder | What it holds |
|---|---|
| `AxiomForce/` | The Unity project (URP 2D). `ProjectSettings/ProjectVersion.txt` names the Editor version. |
| `shared/PixelSpace/` | Coordinate converter (1 unit = 100 pixels, pixel Y points down), a local Unity package also built by plain .NET from `Dotnet~/`. |
| `accounts/` | Django accounts API and PostgreSQL. |
| `tools/` | Art, audio, cutscene and screenshot scripts. |
| `unity-export/` | Local Unity export script. |
| `docs/` | Open items, draw order, art list and translation sources. |
| `reference/screenshots/` | Pictures of how each screen should look. Local only, not in Git: keep a backup. |

## Run

- Open with `unity open AxiomForce` or from Unity Hub, then run the `Boot` scene.
- Use the D-pad or arrow keys to move through the main menu. Play and Squad Roster show the selection highlight while signed out. Sign in or play as a guest to open either option.
- While signed out, move right from Play to reach Epic Account and left to return to Play.
- **With the Epic plugin and its settings** (`AxiomForce/Packages/com.playeveryware.eos/` and `AxiomForce/Assets/StreamingAssets/EOS/`, both local and kept out of Git), see "Sign-in and saves" below.
- **Without them**, the game uses the accounts service, as follows.
- The account service needs the accounts stack. Set `AXIOM_API_BASE_URL` (including `/api`) to use another endpoint.
- Accounts stack: in `accounts/`, copy `.env.example` to `.env`, set its variables in the shell, start a local PostgreSQL, create the `accounts_db` database, then run `.\.venv\Scripts\python manage.py serve` in `backend/` (first time: `python -m venv .venv` and `pip install -r requirements.txt`; see `accounts/backend/README.md`).

## Sign-in and saves (with Epic)

- The [external EOS provider guide](docs/EOS_EXTERNAL_PROVIDERS.md) lists nine disabled providers for future integration and explains how to verify each in the development sandbox.
- Sign in with an Epic account or play as a guest of this computer. Epic account sign-in does not work yet: Epic needs a verified domain first.
- Play needs one successful sign-in. After that, if Epic cannot be reached, the same player continues offline.
- Saves are files on this computer, copied to Epic's cloud after each change. The cloud is merged in at game start. If both copies changed, the one saved later wins and the other is kept beside it as `.conflict`. After an offline start, changes are sent at the next online start.
- "Delete account" erases the saves here and in the cloud. It cannot remove the player's leaderboard score.
- The leaderboard needs a stat and a leaderboard named `campaign_score` (highest value kept) in Epic's developer portal.
- A guest's progress cannot yet be moved to an Epic account.

## Test

- Unity: `unity command test run --mode all --async-tests true --project-path AxiomForce`, then `unity command test status --project-path AxiomForce`.
- Coordinate library: `dotnet test "shared/PixelSpace/Dotnet~/Tests/PixelSpace.Tests.csproj"`.
- Accounts API: in `accounts/backend/`, `.\.venv\Scripts\python manage.py test`.

## Export

Opt-in and only on the owner's instruction: see [unity-export/README.md](unity-export/README.md).

## Status

The game has not been signed off. See [docs/OPEN_ITEMS.md](docs/OPEN_ITEMS.md).
