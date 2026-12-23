# NUnit tests after the C# to GDScript conversion (2026-12-20)

The NUnit project `tests/AxiomForce.Tests` tested the C# game classes, so it was removed with them. The old files are in git history (any commit before the conversion commit). This page says what became of each test class, and what is **not** covered any more. Read the last section first.

## Not ported

Nothing that tests game behaviour is left. Two differences remain:

- `ControllerGlyphCatalogTests` had one case that passed a `null` USB id. `parse_id` takes a `String` in GDScript, which cannot be null, so that case has no equivalent.
- Tests that relied on C# exceptions (an offline store throwing, saving over a newer world version) now check the empty result, the error text or the failed outcome instead, because GDScript has no exceptions.
- Concurrency tests (`Task.WhenAll`) now simulate the race by committing in the middle of a plan, because the stores are synchronous.

## Dropped on purpose

`AbilityTests`, `HealthTests` and `JumpPhysicsTests` tested small helper classes that were defined inside the test files themselves, not game code, so there was nothing to port.

Same-name GdUnit4 suites that already existed with the same number of cases (`OperativeRoster` 14, `WorldPhase1` 10, `ProtectedCrossing` 6, `CharacterProgression` 4, `WorldFingerprint` 2) were not ported a second time. `TouchLayout` (6) and `LocalSaveStore` (4) have larger GdUnit4 suites (7 each).

## Ported (GdUnit4, in `tests/ported/`, extend `tests/support/nunit_suite.gd`)

Made with `tools/convert/nunit2gd.py`, then fixed by hand where the translator could not express the C# (LINQ, static tables, `yield`).

| NUnit class | GdUnit4 suite |
|---|---|
| `AegisProgressTests` | `test_aegis_progress.gd` |
| `NamesProgressTests` | `test_names_progress.gd` |
| `WildfireProgressTests` | `test_wildfire_progress.gd` |
| `NeonRustProgressTests` | `test_neon_rust_progress.gd` |
| `CyberGraveProgressTests`, `FoundryProgressTests`, `NexusProgressTests`, `SpireProgressTests`, `StratosProgressTests`, `ApexBastionProgressTests`, `JudgmentDayProgressTests` | `test_<name>_progress.gd` |
| the eleven `*IntroTests` and `*AftermathTests` classes (they checked duration, scene file, cue file and the catalog row) | `test_later_cutscene_contracts.gd`, one table-driven suite |
| `MusicGainTests` (literal check only) | `test_music_gain_literals.gd` |

## Third pass (2026-12-20)

Hand-ported the remaining cases: `SideMissions` (9), the Kyoto-only tests of `KyotoCity` (17), the rest of `World` and `WorldStorage` (7), `SaveStore` outage test, and the art and media guards (`ArtRegenerationSpec` 3, `ExpansionArt` 2, `LaterCampaignMedia` 2) in `test_art_and_media_specs_ported.gd`. `tests/ported/` now holds 30 suites with 390 cases, all passing headless.

## Follow-up

None for the NUnit port. A headless pass is not the same as playing the game.
