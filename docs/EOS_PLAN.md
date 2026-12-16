# Reimplementing EOS later

Status: **parked.** On 2026-12-16 the owner chose to keep the game local for now. Do not start this until the owner asks.

## What was done on 2026-12-16

- Removed all sign-in: Epic login, Play as Guest, Clerk, the account box, cloud saves, presence and their tests.
- Saves are local only, in `saves/local/`, opened by `Scripts/Runtime/LocalPlayerSaves.cs`. On first run it copies in the newest save from the old per-player folders, without that folder's `sync.json`.
- Removed the leaderboard completely: score submission, `ScoreGuard`, the screen, its prefab, its tests and its text. The owner does not want it back.
- The EOS plugin (`Packages/com.playeveryware.eos/`) is untracked and still on disk. Its settings (`Assets/StreamingAssets/EOS/`) were deleted on the owner's instruction; recreate them from the Epic Developer Portal when EOS comes back.

## Where the old code is

Commit `cd8aaaa9` in this repository is the last one with EOS. To read a file: `git show cd8aaaa9:<path>`.
Paths are under `AxiomForce/Assets/AxiomForce/`:

- `Scripts/Eos/` (Epic SDK calls and assembly definition)
- `Scripts/Runtime/PlatformServices.cs`, `AuthManager.cs`, `UploadConsentDialog.cs`
- `Scripts/Core/managers/SyncedSaveStore.cs`, `CloudSaveSync.cs`, `UploadConsent.cs`
- Tests: `Tests/EditMode/Core/CloudSaveSyncTests.cs`, `OfflineUploadConsentTests.cs`, `Tests/PlayMode/PlatformSignInTests.cs`, `UploadConsentDialogTests.cs`

## What to bring back

Only features that existed before, and no sign-in screen. Use EOS Device ID login, silently.

| Feature | When reimplementing |
|---|---|
| Cloud copy of saves, with the Upload / Not now / Discard question after playing offline | Bring back |
| Deleting the cloud saves (was the Delete Account button) | Bring back as "Delete cloud data" |
| Presence ("in the main menu") | Needs an Epic account login. Only with the Epic Games Store release |
| Epic account login, Play as Guest button, account box, Clerk | Stays removed |
| Leaderboard and score submission | Stays removed |
| Achievements, player analytics | Never existed. Out of scope |

## Steps

1. Restore the files above from `cd8aaaa9`, cutting the leaderboard, score, Clerk, HTTP, Epic account and remembered-player code out of them.
2. At boot, open `saves/local` first and unlock Play. Connect to EOS afterwards, in the background, and attach cloud sync only if that succeeds.
3. Add "Delete cloud data" next to the existing delete actions.
4. Test: Play works with no plugin, no config, no network and a failed login; local saves survive each; nothing from offline play uploads without a yes; tests never contact Epic.

## Risks

- `saves/local` has no `sync.json`, and Epic's cloud may still hold an older copy of the owner's save. The first connection must ask before either copy replaces the other. This is the main way progress could be lost. Test it first, on a copy of the save.
- A Device ID belongs to one device, so cloud saves will not follow a player to a new PC.
- Recreated `StreamingAssets/EOS/` files ship in every build. Check that the `GameClient` policy allows only Connect and Player Data Storage.
- A privacy policy must mention that saves are uploaded.
