# NUnit tests after the C# to GDScript conversion (2026-12-20)

The NUnit project `tests/AxiomForce.Tests` tested the C# game classes, so it was removed with them. The old files are in git history (any commit before the conversion commit). This page says what became of each test class, and what is **not** covered any more. Read the last section first.

## Not ported (no equivalent test exists yet)

These NUnit classes were deleted without a GdUnit4 port. Where an older GdUnit4 suite covers the same area, it is named, but it was **not** checked line by line against the NUnit cases, so treat the count as the upper bound of what was lost.

| NUnit class | Cases | Closest surviving GdUnit4 suite |
|---|---|---|
| `ControllerGlyphCatalogTests` | 49 | `test_controller_glyphs.gd` (10) |
| `KyotoCityTests` | 28 | `test_kyoto_city.gd` (4) |
| `WorldExpansionTests` (phase 1) | 18 | `test_world_expansion_phase1.gd` (3) |
| `WorldExpansionPhase2/3/4Tests` | 9 / 16 / 8 | `test_world_expansion_phase2/3/4.gd` (3 each) |
| `LocaleCatalogTests` | 14 | `test_written_localization.gd` (different scope) |
| `InputPromptFamilyTests` | 15 | `test_input_prompts.gd` (25) |
| `WorldTests` | 9 | `test_neo_kyoto_world.gd` (2) |
| `SideMissionsTests`, `SideMissionsSaveTests` | 9, 4 | none found |
| `KyotoSaveTests`, `SaveStoreTests`, `CampaignSettlementTests` | 4, 5, 4 | `test_local_save_store.gd`, `test_campaign_results_save.gd`, `test_world_save.gd` |
| `ActTransitionTests` | 3 | none found |
| `ArtRegenerationSpecTests`, `ExpansionArtTests`, `LaterCampaignMediaTests` | 3, 2, 2 | none (image-size and file checks; `tools/assets/audit_images.py` does the size check) |
| `MusicGainTests`, `VoiceGainTests` | 2, 2 | `test_gain_tables.gd`; the mission-music literal check is `tests/ported/test_music_gain_literals.gd` |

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

## Follow-up

Port the "not ported" rows above, starting with the largest (`ControllerGlyphCatalogTests`, `KyotoCityTests`, the world-expansion phases). The translator (`nunit2gd.py`) needs the C# game sources to learn class names, so run it against a checkout of the last commit that still has them (`git worktree add` an older commit), then copy the generated file in.
