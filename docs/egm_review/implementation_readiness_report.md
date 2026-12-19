# Goldfish Review Report: Stage 9 (Implementation Readiness)

**Target:** `docs/egm_review/side_missions_design.md` (DetailedRange, lines 37-73)

## Reviewer Status

| Reviewer | Status |
| --- | --- |
| `egm-implementation-readiness` | completed (checked the plan against the real changed files) |
| `egm-codebase-details` | completed (did not run tests; test claims unchecked) |
| `egm-style` | completed (did not open the codebase) |

Reviewers ran as general-purpose subagents reading the persona files, not as isolated registered `egm:` agents.

## Verified as matching the code (codebase-details)
`OperationSpec` and `CitySpec.SecondOperation`; `Operations(spec)` ids `op_{city}` and `op_{city}_2` at `HubPoint(district, 0, 60)`; Beirut and Mothership pass a `SecondOperation`; the four catalog paths point at `app://scenes/gameplay/*_op.scene` and `WorldCatalog.BuildContent` filters by `BuiltSideOperationIds`; `Phase14Scenes.BuildAll` lists the six scenes; `EditorBuildSettings.asset` registers them and the scene files exist; `CompleteOperationAsync` finds the owning city, rejects an unvisited one with `PrerequisitesNotMet`, pays through `OperationReward` in one slot commit; `LoadSideMissionsAsync`, `SelectSideMissionAsync` and the `FrontEndSelectors` call exist; `export.ps1` accepts only `windows`; test counts 9, 4 and 1 match.

## Blocker (implementation-readiness)
1. **No exact file list.** The plan uses bare file names, never marks files Create, Modify or Delete, and does not name the six scene files (`floodgate_sluice_op`, `storm_observatory_op`, `palace_vault_op`, `solar_station_purge_op`, `beirut_cedar_depot`, `mothership_growth_spire`). The 12 scenes the builder rewrites are not named.
2. **Level classes have no spec.** Operation ids, overridden members and platform geometry are left to the implementer, and no beatability limit (such as a maximum jump gap) is given.
3. **No phasing or order.** The scenes must exist before the scene tests and build settings pass, and the catalog filter depends on the scene paths; the plan gives no order.

## Major
4. Terminals for the four Los Angeles levels: the plan does not say whether they already exist from the catalog's `WorldPoint` values.
5. `WorldContentCatalog` edit: the four ids, the old and new paths, the set's type (`HashSet<string>`), and that the other 12 keep `side_ops` paths are missing.
6. `CompleteOperationAsync` is existing code (not in the changed-file list). The plan omits the status handling: only `Success` and `AlreadyCommitted` count as ok, every other status (for example `PrerequisitesNotMet`) leaves the player on Retry, and `AlreadyCommitted` shows no reward text. It also omits that `_token` is a per-run GUID, that preview play skips saving, and the repeat limit (`MaxPaidRepeatClears = 5`; Sparks on the first clear, `RepeatCredits` on clears 1 to 5, then 0).
7. `SideMissionList.Entries` algorithm is not given: empty when the home record is null; Los Angeles needs `Mission >= 1`; other cities use `CityRegistry.IsOpen` plus a non-null record; registry order; clears from `OperationClears`.
8. Save helpers: `LoadAllRecordsAsync` also turns damaged or unsupported records into null (contradicting the `Read` comment that damage must throw), so a damaged city save hides its levels; a damaged Los Angeles record empties the whole list. `SelectCityForOperationAsync` also sets the slot's `Character` field (so "changes nothing else" in the plan is not exact), does nothing if the value already matches, and throws on `session <= 0` or a missing Los Angeles record.
9. Screen: button position and size, panel size, row format, empty and error lines, modal and Back handling, the `launching` guard, the `isBusy` callback, null returns for stale selection, and `PrepareMission(max(1, UnlockedLevels))` are unspecified.
10. Translations: the five keys are unnamed, and the plan does not say how the CSV (18 columns), TSV and JSON stay in step or where the wording came from.
11. Export change: which targets, the `.aab` handling and `DefaultOutputFor` entries were removed, where the check sits, and that `AGENTS.md` and `workspace.md` still describe Android and iOS exports and the app-store rules.
12. Test plan lists counts, not cases or assertions; populated list, launch, rejected clear and damaged-save paths are untested; scene tests check existence only.
13. Style: say which 12 scenes the builder rewrites and whether the restore is needed each run; give per-class pass counts; state what the caller sees when an unvisited city is rejected; give the reward numbers; explain `HubPoint` units.

## Nit
- Beirut's second district is 3 and the Mothership's is 1; both operations use rewards 250 and 60.
- `WorldCatalog.cs` needs `using System.Linq`.
- Name the command or menu path for `Phase14Scenes.BuildAll`.
- A city with a recruited operative but `Mission == 0` would still be listed (only Los Angeles checks `Mission >= 1`).
- Doc comments in the new level classes use lowercase starts and British spelling.
- The reading list uses inconsistent path forms.
- `docs/OPEN_ITEMS.md` is not in the reading list.
- Say that the older tests were widened, not only changed.
