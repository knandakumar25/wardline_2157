# NUnit tests after the C# to GDScript conversion (2026-12-20)

The NUnit project `tests/AxiomForce.Tests` tested the C# game classes, so it was removed with them. The old files are in git history (any commit before the conversion commit). This page says what became of each test class, and what is **not** covered any more. Read the last section first.

## Not ported (no equivalent test exists yet)

These NUnit cases were deleted without a GdUnit4 port. Where an older GdUnit4 suite covers the same area it is named, but it was **not** checked line by line.

| NUnit class | What is missing | Why |
|---|---|---|
| `KyotoCityTests` (28 cases) | 17 of 28 cases: the per-city `TestCaseSource` rows were folded into loops, so the count differs; the "geography is compact and every district populated" test was dropped | record `with`, JSON of `WorldSave` |
| `WorldTests` (9) | arrival positions, generation stability, streaming soak, save-version and finale-return tests (5 of 9) | record `with`, JSON, C# exceptions |
| `SideMissionsTests` (9) | all 9 | local functions and dictionary initialisers the translator cannot read |
| `SaveStoreTests` (5) | `OutagesAreReportedNotHidden` | needs C# exceptions |
| `LocaleCatalogTests`, `ArtRegenerationSpecTests`, `ExpansionArtTests`, `LaterCampaignMediaTests` | art specs (7 cases) | file and image checks; `tools/assets/audit_images.py` covers sizes |
| `ControllerGlyphCatalogTests` | the one `null` USB id case | GDScript has no null string |

## Ported by hand or by `nunit2gd.py` in the second pass (2026-12-20)

`ActTransition` (3), `CampaignSettlement` (4), `ControllerGlyphCatalog` (48), `InputPromptFamily` (15), `KyotoSave` (4), `LocaleCatalog` (14), `SideMissionsSave` (4), `WorldExpansion` phases 1 to 4 (12, 9, 16, 8), `SaveStore` (4), `KyotoCity` (11 functions), `World` (4). Some outcomes differ on purpose: GDScript has no null strings or nullable ints, so "null" became `""` or `0` in the assertions.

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

Port the "not ported" rows above. The translator (`nunit2gd.py`) needs the C# game sources to learn class names, so run it against a checkout of the last commit that still has them (`git worktree add <dir> 0b10447d`, copy `tools/convert/` and `tests/support/` in), then copy the generated file here and fix by hand. Added this pass: dictionary initialisers, LINQ helpers (`nu_first`, `nu_count_where`, `nu_select_many`, `nu_distinct`), enum and constant name maps.
