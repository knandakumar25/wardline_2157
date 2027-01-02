# Open items (2026-12-31)

## Release

- **Not signed off.** The game has not been played through by hand. The owner has tried parts, including local co-op in Mission 1 and the Los Angeles walk-in buildings.
- **No export has been run** on any system.
- **itch.io:** what the page carries is undecided (`docs/agents/product.md`). Steam and Epic releases come later.
- **Old name still shown:** "AXIOM FORCE" is on the main menu and game home status lines, in one aftermath screen and possibly in the title art (`assets/images/axiom_force_title_2d.png`). Screenshots in `reference/screenshots/` are of the old 2D game.
- **Before publishing, not rechecked since 2026-12-25:** the licence of `assets/music/arcade-game-jump-*.mp3`, the voice service plan's terms, and an AI-content disclosure on the store page.
- **Website:** the game will be paid, and Vercel's Hobby plan is non-commercial. Move or upgrade before it goes on sale.

## Game

- **3D gaps:** the 2D platforming, climbs and ferries have no 3D counterpart. The map, on-screen text and results panels are still flat 2D. Frame rate has not been measured.
- **Walk-in buildings:** the owner will return to the museum and station design.
- **Online co-op** is development only. A hosted game with the access key has not been run, and the AWS stack should be deleted when not testing.
- The last GitHub check had Windows and Linux timing failures, fixed since but not rerun there.

## Platforms and stores

- **Store readiness is blocked:** the app's own iOS privacy manifest (`PrivacyInfo.xcprivacy`; only the EOS SDK's is present) is missing. The last store check (2026-12-26) said `BLOCKED.`
- **Android package name, iOS bundle identifier and signing** are not set (deferred by the owner).
- **macOS signing and notarization and the iOS archive** must be done on a Mac.
- **Linux, macOS and iOS builds:** code and export settings are in place and compile, but none has been exported or run. To check on each system: the game starts, Epic's library loads and achievements arrive. Also check that macOS signing settings allow .NET and Epic's library, and that the iOS framework (added by `addons/eos_ios`) loads. Account sign-in and cloud saves are enabled on macOS and Linux (try each provider there). Android and iOS have none: they need a different sign-in method (owner decision).

## Tools and services

- The scripts in `tools/cutscene/` have not been run against this folder layout, and many scripts under `tools/` still use the old `AxiomForce/Assets/` path.
- **Epic Online Services:** not yet tried: 12 of the 13 achievement unlocks, a second computer, the cloud-save conflict choice, a real in-game account deletion, and any exported build. Login, stats, one unlock, cloud-save upload and read-back, and Google, Amazon and email sign-in have worked on one computer (`docs/EOS_PLAN.md`).
- **Privacy policy:** name and contact email are live (2026-12-25, website `d005d72`). Its legal reasons have not been checked by anyone qualified.
