# Wardline 2157

A 2D cyber-action platformer with a twelve-mission campaign and a top-down open world, built in Unity.

The [Wardline 2157 soundtrack](docs/WARDLINE_SOUNDTRACK.md) ships 21 instrumentals, including a dedicated gameplay loop for each campaign mission. Continue after the final results to view the skippable campaign credits. The soundtrack record lists the cue assignments, local listening playlists, and 14 passing focused Unity checks.

## Layout

| Folder | What it holds |
|---|---|
| `AxiomForce/` | The Unity project (URP 2D). `ProjectSettings/ProjectVersion.txt` names the Editor version. |
| `shared/PixelSpace/` | Coordinate converter (1 unit = 100 pixels, pixel Y points down), a local Unity package also built by plain .NET from `Dotnet~/`. |
| `tools/` | Art, audio, cutscene and screenshot scripts. |
| `unity-export/` | Local Unity export script. |
| `docs/` | Open items, draw order, art list and translation sources. |
| `reference/screenshots/` | Pictures of how each screen should look. Local only, not in Git: keep a backup. |

## Run

- Open with `unity open AxiomForce` or from Unity Hub, then run the `Boot` scene.
- JetBrains Rider integration is configured via `com.unity.ide.rider` in `AxiomForce/Packages/manifest.json`.
- Use the D-pad or arrow keys to move through the main menu.

## Saves

- There is no sign-in screen and the game needs no connection. Saves never leave this computer.
- Optional: with the EOS plugin installed and its config in `AxiomForce/Assets/StreamingAssets/EOS/` (both untracked), the game signs in to Epic Online Services silently with a Device ID once the saves have loaded. If that fails, nothing changes for the player.
- Saves are kept on the computer in `saves/local/` under Unity's data folder (`LocalLow/Axiom Force/Wardline 2157/` on Windows), in a SQLite database.
- On the first start, the most recently used save from an earlier build with Epic sign-in is copied in. The earlier files are left as they are.
- Saved games can be deleted one at a time or all at once from Continue on the main menu.

## Test

- Unity: `unity command test run --mode all --async-tests true --project-path AxiomForce`, then `unity command test status --project-path AxiomForce`.
- Coordinate library: `dotnet test "shared/PixelSpace/Dotnet~/Tests/PixelSpace.Tests.csproj"`.

## Side missions

After Mission 1, the mission select screen has a **Side missions** button. It lists optional levels outside the 12-mission story: four in Los Angeles (Reservoir Sluice Defense, Storm Observatory Raid, Palace Vault Reclamation, Solar Substation Purge) plus the operations already in the other places, including a second one in Beirut and on the Xelthara Mothership. A level appears once its place is open and has been visited. The first clear pays Sparks and repeats pay a few credits. The same levels also start from terminals in the open world. None of this changes campaign progress. Each operation is "destroy the beacon, open the gate, reach the exit"; the beacon takes sword hits, and the objective line shows each stage. One level (The Cedar Depot) was played to the beacon with real key input on 2026-12-19; the other levels and the exit were not hand-played.

## Export

Opt-in and only on the owner's instruction. Windows is the only export target (the Linux, Android, macOS and iOS targets were removed on 2026-12-18): see [unity-export/README.md](unity-export/README.md).

## Status

The game has not been signed off. See [docs/OPEN_ITEMS.md](docs/OPEN_ITEMS.md).

The open world also has Rio de Janeiro, Reykjavik, Sydney and the Xelthara Mothership, reached from the Skyport once Mission 12 is cleared. They are untested by hand. See [docs/OPEN_WORLD_EXPANSION.md](docs/OPEN_WORLD_EXPANSION.md).
