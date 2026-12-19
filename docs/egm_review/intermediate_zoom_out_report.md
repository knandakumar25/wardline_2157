# Goldfish Review Report: Stage 8 (Intermediate Zoom Out)

**Target:** `docs/egm_review/side_missions_design.md` (whole file, lines 1-73)

Reviewer `egm-zoom-out` (general-purpose subagent reading the persona file). Status: completed. It opened `SideMissionList.cs` and grepped for `IsOpen` and `BuiltSideOperationIds`; the earlier reports' other code claims were carried forward, not re-verified. The note was not edited after Stages 5 to 7, so all earlier Major findings still stand.

## Blocker
None. The two Stage 7 blockers (no Alternatives section, no Risks section) still stand, because no stage added either section.

## Still standing from earlier stages
Resume city saved before the level starts; rejected clear leaves the player on Retry; unreasoned Windows-only export in "Behaviour"; hand-kept allow-list for Los Angeles operations; one-off `SecondOperation` shape; visibility rule in three places with unreadable records treated as "never visited".

## Major (new at architecture level)
1. **The note names the problem, not the root cause.** The two defects were in `CityOperationMission.SaveRewardAsync`, which serves the 10 existing operations, so the fix is a bug fix in its own right. Reusing `WorldTransactionService.CompleteOperationAsync` is the right reuse; state the principle (all operation clears go through one service call, level classes hold no save logic) and name the test that covers the fix (no test calls `SaveRewardAsync` itself).
2. **Two places decide whether an operation can start.** Terminals are limited by reach plus the visited check inside `CompleteOperationAsync`. The list uses `CityRegistry.IsOpen` plus "record exists", with a Los Angeles special case (`isHome && Mission < 1`, `SideMissionList.cs:36`) that bypasses `IsOpen`. Say which is authoritative, or use one shared predicate.
3. **The list adds four things to maintain** (`SideMissionList`, `LoadAllRecordsAsync`, `SelectCityForOperationAsync`, `FrontEndSideMissions`) for content terminals already launch. `SelectCityForOperationAsync` exists only so the list can launch from outside the open world, and it is the cause of the pre-launch save. Launching with an in-memory resume city removes that method and the stale-write risk. Weigh this in an Alternatives section.
4. **Six subclasses for small variation.** Six `BeaconOperationMission` subclasses, six scenes and six builder entries, where only layout and text differ. Say why subclasses and not one class plus per-level data.

## Nit
- `git checkout` after `Phase14Scenes.BuildAll` is a workaround; the builder should build only the requested scenes.
- The `_2` id suffix caps a place at two operations; say two is the intended maximum.
- Older tests were widened to accept `scenes/gameplay` paths; say so.
- `BuildScript.PerformBuild` throws on other targets; say whether they are retired or paused.
- Known gaps have no owner or exit condition; the populated list, the selection path and the resume-city save are the ones that matter.

## Summary
The change is small and reuses the existing template, catalog and transaction service. Three things are open at the architecture level: the missing Alternatives and Risks sections, the pre-launch save the list needs and terminals do not, and eligibility decided in two places with different rules. The note does not yet justify the screen's extra parts or the subclass-per-level structure against simpler options.
