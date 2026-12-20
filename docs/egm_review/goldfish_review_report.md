# Goldfish Annotated Review Report

**Target:** `docs/egm_review/side_missions_design.md` (full file) and the code it describes
**Source reports:** `zoom_out_report.md`, `comprehension_report.md`, `critic_report.md`, `intermediate_zoom_out_report.md`, `implementation_readiness_report.md` (same folder)

The same issue was raised in several stages, so findings are grouped into 19 issues. Each lists every stage that raised it. Severity is the highest any reviewer gave. Nits are folded into the issue they belong to or declined at the end. I wrote the note and the code under review, so each CONTEST cites evidence a reviewer could read.

## Prioritized Findings & AI Suggestions

### [Issue 1] [zoom-out, critic, intermediate zoom-out, implementation-readiness, codebase-details] - Severity: Major
*   **Affected Scope:** `CityOperationMission.cs` `SaveRewardAsync` (lines 96-126); note lines 22, 49
*   **Discrepancy Description:** Only `Success` and `AlreadyCommitted` count as ok. `PrerequisitesNotMet` ("City has not been visited") and `InvalidOperation` can never succeed on retry, yet the panel offers Retry forever and no way out. `AlreadyCommitted` shows no reward text. The note says nothing about this.
*   **Rationale:** A player can be stuck on the results panel of a level they just beat.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** Valid. Confirmed in the code.
*   ***Proposed Edit:***
    *   Location: `CityOperationMission.SaveRewardAsync`, `OnContinue`
    *   Change: Treat `PrerequisitesNotMet` and `InvalidOperation` as final: show "Could not save this clear" with a Return button that leaves the level. Keep Retry for `DatabaseError` and conflicts. On `AlreadyCommitted` show "Clear already recorded". Add a test for each status. Note the behaviour per status in the document.

### [Issue 2] [zoom-out, critic, intermediate zoom-out, implementation-readiness, codebase-details] - Severity: Major
*   **Affected Scope:** `LevelCatalogBridge.SelectSideMissionAsync` (lines 93-103), `WorldStorage.SelectCityForOperationAsync`; note lines 24, 55, 58
*   **Discrepancy Description:** The resume city is written to the save before the level loads. A crash, quitting mid-level or a failed scene load leaves the resume city changed. The write also runs before the stale-selection check.
*   **Rationale:** The world could reopen in the wrong city after an abandoned level.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** Valid. Two options. A (reviewer's): keep the launch city in memory and write `CurrentCity` in the same commit as the clear; removes `SelectCityForOperationAsync` but needs a new field on the host and a change to `CompleteOperationAsync`, and an abandoned run would then return to the old city. B: keep the early write, run the stale check first, and record in the note that an abandoned level leaves the resume city on that level's city. A is cleaner; B is smaller. I recommend B plus the note, because A changes the reward transaction that Issue 1 also touches.
*   ***Proposed Edit:***
    *   Location: `SelectSideMissionAsync`, Risks section of the note
    *   Change: B: check account and slot identity before the write and again after it; add a Risks entry. If you pick A, I will draft it separately.

### [Issue 3] [zoom-out, critic, comprehension, implementation-readiness, codebase-details] - Severity: Major
*   **Affected Scope:** `WorldStorage.LoadAllRecordsAsync` (`WorldSave.cs` lines 207, 211); note lines 23, 55
*   **Discrepancy Description:** `InvalidOperationException` from `Read` (a damaged or unsupported record) becomes null, so the list hides that city (or everything, if the Los Angeles record is damaged) and shows the same empty line as "nothing unlocked". This contradicts the `Read` comment that damage must throw.
*   **Rationale:** A damaged save silently removes content with no message.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** Valid. Confirmed in the code.
*   ***Proposed Edit:***
    *   Location: `LoadAllRecordsAsync`, `FrontEndSideMissions.Show`
    *   Change: Return the ids of places whose records could not be read; show "Some places could not be read" in the panel. Let a damaged Los Angeles record throw so the existing "Save failed" path shows. Add a test with a damaged city record.

### [Issue 4] [zoom-out, critic, intermediate zoom-out, comprehension] - Severity: Major
*   **Affected Scope:** `SideMissionList.cs` lines 34-36; note lines 20-23
*   **Discrepancy Description:** Eligibility is decided by the terminals, by the list (`IsOpen` plus "record exists" plus a Los Angeles `Mission >= 1` special case) and by `CompleteOperationAsync`'s visited check. The note does not say which is authoritative.
*   **Rationale:** The rules could drift.
*   ***AI Suggestion:*** CONTEST (code), PROPOSE FIX (note)
*   ***Justification:*** The three are not independent rules. Travel to a place already goes through `CityRegistry.IsOpen` in `NeoKyotoWorld.OpenSkyport`, and the list calls the same function, so there is one authority for "open". "Visited" is the existence of the city record, which is exactly what `CompleteOperationAsync` checks. The Los Angeles `Mission >= 1` rule mirrors the product rule that the open world starts after Mission 1 (`docs/agents/product.md`). The note should state this.
*   ***Proposed Edit:***
    *   Location: note "List rules"
    *   Change: Add a short paragraph naming `CityRegistry.IsOpen` as the single "open" rule and the record check as the single "visited" rule, with the Los Angeles exception and its reason.

### [Issue 5] [critic, zoom-out, structural] - Severity: Blocker
*   **Affected Scope:** whole note (lines 1-36)
*   **Discrepancy Description:** No Alternatives Considered section. Decisions (6 levels not 26, same template, list plus terminals, `op_{city}_2` ids, early resume-city write, subclass per level) have no recorded trade-offs.
*   **Rationale:** Required by the feature-spec standard.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** Valid.
*   ***Proposed Edit:***
    *   Location: new section after "What the owner decided"
    *   Change: Add "Alternatives considered": all 26 levels (too large, the owner cut it to 6), new mechanics (needs new code and tests, the owner chose the template), terminals only (the owner chose to add the list), in-memory resume city (Issue 2), array of operations in `CitySpec` (touches every city file, deferred), data-driven level class (Issue 8).

### [Issue 6] [critic, structural] - Severity: Blocker
*   **Affected Scope:** whole note
*   **Discrepancy Description:** No Risks & Mitigations section. Known gaps lists unverified items without mitigations.
*   **Rationale:** Required by the standard.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** Valid.
*   ***Proposed Edit:***
    *   Location: replace "Known gaps"
    *   Change: Make it "Risks and mitigations" with one line each: rejected clear (Issue 1), abandoned level (Issue 2), damaged record (Issue 3), reward farming (repeat limit `MaxPaidRepeatClears = 5`), unplayable level (hand-play still missing; owner and exit condition: owner plays each level once), screen paths untested (Issue 14).

### [Issue 7] [critic, structural, zoom-out, intermediate zoom-out] - Severity: Major
*   **Affected Scope:** note lines 5-16, 26, 63-64; `export.ps1`, `BuildScript.cs`
*   **Discrepancy Description:** The Windows-only export is unrelated to side missions, sits in "Behaviour", has no recorded reason, and throws for other targets. `AGENTS.md` and `workspace.md` still describe Android and iOS exports and the app-store skill.
*   **Rationale:** A reader cannot tell why it is here or what else must change.
*   ***AI Suggestion:*** ESCALATE (the instruction files) and PROPOSE FIX (the note)
*   ***Justification:*** The decision is the owner's, given in chat on 2026-12-18: "remove all other exports except for Windows". No file a reviewer could read records it. The note should record it and move it out of "Behaviour". Whether `AGENTS.md`, `workspace.md` and `docs/agents/store.md` should now drop their Android and iOS text is a decision only the owner can make.
*   ***Proposed Edit:***
    *   Location: note, new "Separate change" section
    *   Change: Move the export text there with the owner's instruction, the date and the consequences (`PerformBuild` throws for other targets; store settings in `ProjectSettings` untouched). Do not edit `AGENTS.md` or `workspace.md` without the owner's say.

### [Issue 8] [intermediate zoom-out] - Severity: Major
*   **Affected Scope:** the six level classes; note lines 45-46
*   **Discrepancy Description:** Six subclasses plus six scenes where only layout and text differ; why not one class plus data?
*   **Rationale:** Repeated structure.
*   ***AI Suggestion:*** CONTEST
*   ***Justification:*** All ten existing operations follow the same pattern (for example `RioCableStationMission`, `KyotoKamoLocksMission`, each a `BeaconOperationMission` subclass with its own `BuildGeometry`), and the scene builder in `Phase14Scenes` pairs one scene with one class. Changing the pattern would touch ten existing levels and is outside the owner's scope. The note should say this in one line.
*   ***Proposed Edit:***
    *   Location: "Alternatives considered"
    *   Change: One line: "Subclass per level follows the ten existing operations; a data-driven level class would change all of them."

### [Issue 9] [zoom-out, intermediate zoom-out] - Severity: Major
*   **Affected Scope:** `WorldContentCatalog.BuiltSideOperationIds`; note lines 20, 43
*   **Discrepancy Description:** A hand-kept allow-list filters the 16-entry catalog; 12 entries keep dead scene paths; the catalog still says "Exactly 16".
*   **Rationale:** Drift risk when the next level is built.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** Partly valid. A `Built` flag would be cleaner but touches every catalog entry and the pinned tests; the allow-list plus the existing scene-exists test (`SideMissionsTests.EveryOperationSceneFileExists`) already catches a listed level with no scene. The remaining gap is knowledge.
*   ***Proposed Edit:***
    *   Location: note, plan section on the catalog
    *   Change: Add "To build the next Los Angeles level: add a scene path change, add its id to `BuiltSideOperationIds`, add the scene to `Phase14Scenes`." Change the catalog comment so it no longer says all 16 are offered.

### [Issue 10] [zoom-out, intermediate zoom-out] - Severity: Major
*   **Affected Scope:** `CityBuilder.cs` (`OperationSpec`, `SecondOperation`); note line 40
*   **Discrepancy Description:** A nested optional record beside four flat first-operation fields; the `_2` suffix caps a place at two.
*   **Rationale:** Lopsided shape.
*   ***AI Suggestion:*** PROPOSE FIX (note only)
*   ***Justification:*** The reviewers say an array would be cleaner but larger than the owner's scope. Agreed. The note should say so and say two is the intended maximum.
*   ***Proposed Edit:***
    *   Location: "Alternatives considered"
    *   Change: One line recording the deferral and the two-per-place maximum.

### [Issue 11] [comprehension, style, critic, structural] - Severity: Major
*   **Affected Scope:** note lines 1-36
*   **Discrepancy Description:** Undefined terms and uncalibrated claims: "receipt token" (a per-run GUID, so "cannot pay twice" holds within one run only), "the existing limit" (`MaxPaidRepeatClears = 5`: Sparks on the first clear, `RepeatCredits` on clears 1 to 5, then 0), "home record" (the Los Angeles record, which also stores `CurrentCity`), "never paid" and "always saved" with no evidence, "chosen at random" (a random pick made on 2026-12-18, final unless the owner changes it), "operations/missions/levels" used interchangeably, "story progress" versus economy (a clear changes shared Sparks and credits, not mission progress), 26 = 16 + 10 never reconciled.
*   **Rationale:** A fresh reader cannot follow or check the claims.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** Valid; a human reader needs these (not only a subagent).
*   ***Proposed Edit:***
    *   Location: note lines 1-36
    *   Change: Add a short "Terms" paragraph; give the repeat limit and the numbers; name the code path for the old defects (`SaveRewardAsync` never called `CompleteOperationAsync` and saved via `WorldStorage.SaveAsync` to the Los Angeles record); say "economy but not mission progress"; reconcile 26 = 16 Los Angeles entries + 10 other places.

### [Issue 12] [structural, comprehension] - Severity: Major
*   **Affected Scope:** note lines 5-16, 29-35
*   **Discrepancy Description:** No Goals and Non-Goals section; the two defects are buried; known gaps duplicate lines 13 and 25 and "no manual play" is not separate from "tests passed"; the preview-play line contradicts itself; the changed-file list is a forward reference; "unrelated churn" is undefined.
*   **Rationale:** Structure.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** Valid.
*   ***Proposed Edit:***
    *   Location: note lines 1-36
    *   Change: Reorder to Problem (defects first), Goals, Non-goals, Decisions, Behaviour, Alternatives, Risks. Name the excluded churn files and say what changed in `ProjectVersion.txt` and the package manifest (an Editor version bump and the Rider package re-add, left uncommitted on purpose). Merge the duplicate gap lines.

### [Issue 13] [implementation-readiness, codebase-details, style] - Severity: Blocker
*   **Affected Scope:** note lines 37-73
*   **Discrepancy Description:** No exact file list with Create, Modify or Delete; scene file names missing; level classes not specified (ids, members, geometry, no beatability limit); no build order; terminals for the four Los Angeles levels, the catalog edit, `SideMissionList` rules, save-helper error behaviour (including that `SelectCityForOperationAsync` also rewrites the slot's `Character` field with the unchanged value), screen details, translation keys, export details, test cases and the `BuildAll` command are underspecified.
*   **Rationale:** The standard says a fresh engineer must be able to rebuild the change from the plan.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** Valid. The code exists and matches, so the missing detail can be written from it.
*   ***Proposed Edit:***
    *   Location: replace the Detailed Implementation Plan
    *   Change: Rewrite as phases (1 data and catalog, 2 level classes and scenes, 3 reward path, 4 list rules and save helpers, 5 screen and translations, 6 tests, 7 export), each with a Create/Modify list using repo-relative paths, the six scene names, the six ids, the status handling, the algorithm of `Entries`, the save helpers' errors, the five translation keys, the `Phase14Scenes.BuildAll` command (`old-engine command script eval 'AxiomForce.Editor.Phase14Scenes.BuildAll();'`) and the 12-scene restore step, and test names with what each asserts.

### [Issue 14] [critic, style, implementation-readiness, intermediate zoom-out] - Severity: Major
*   **Affected Scope:** tests; note line 67
*   **Discrepancy Description:** No test calls `SaveRewardAsync` itself; populated list, launch, stale selection, rejected clear and damaged-save paths are untested; the older tests were widened, not only changed.
*   **Rationale:** The fixes in Issues 1 to 3 need tests.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** Valid. Part of it follows from Issues 1 to 3.
*   ***Proposed Edit:***
    *   Location: `SideMissionsSaveTests`, `SideMissionsScreenTests`
    *   Change: Add tests for each rejected status, a damaged city record, and a populated list in the screen test using the in-memory store. Say in the note which tests prove which behaviour and that the widened tests still reject any other prefix.

### [Issue 15] [zoom-out, critic] - Severity: Major
*   **Affected Scope:** `LevelCatalogBridge.LoadSideMissionsAsync`; note line 23
*   **Discrepancy Description:** The list is read once when the panel opens; selection checks only account and slot identity.
*   **Rationale:** A stale list.
*   ***AI Suggestion:*** CONTEST
*   ***Justification:*** Between listing and choosing, the only things that can change are the slot or account (checked in `SelectSideMissionAsync`) because clears and unlocks only increase; a place never becomes less open. A level in a listed place stays startable. The note should say so.
*   ***Proposed Edit:***
    *   Location: Risks section
    *   Change: One line: "Unlocks only grow, so a listed level stays startable; slot or account changes are rejected at launch."

### [Issue 16] [zoom-out, comprehension] - Severity: Major
*   **Affected Scope:** `LevelCatalogBridge.cs` line 83; note lines 23, 25, 33-34
*   **Discrepancy Description:** Preview play (no campaign slot) gets an always-empty list, stated as a gap, not a decision.
*   **Rationale:** Unclear intent.
*   ***AI Suggestion:*** ESCALATE
*   ***Justification:*** Whether preview play should offer the list needs the owner's decision. Terminals work in preview play. Without a slot there is no place record, so a list launch would have nowhere to save a clear.
*   ***Proposed Edit:***
    *   Location: "Decisions"
    *   Change: Record the owner's answer.

### [Issue 17] [zoom-out, critic] - Severity: Nit
*   **Affected Scope:** note lines 13, 16
*   **Discrepancy Description:** Beirut and the Mothership were drawn at random; the Mothership level appears only after Mission 12, so most players see it late.
*   **Rationale:** Value of the draw.
*   ***AI Suggestion:*** PROPOSE FIX
*   ***Justification:*** The owner asked for a random choice of places ("choose at random and don't do all cities"), so the draw is a decision, not a missing rationale. Say so, and state when each level appears.
*   ***Proposed Edit:***
    *   Location: "Decisions"
    *   Change: "The owner asked for a random choice of places; the draw gave Beirut (open once Kyoto's operative joins, see `IsOpen`) and the Mothership (after Mission 12)." Check the Beirut rule against `BeirutCity.cs` before writing it.

### [Issue 18] [critic, intermediate zoom-out] - Severity: Nit
*   **Affected Scope:** note; `Phase14Scenes.BuildAll`
*   **Discrepancy Description:** The builder rewrites 12 existing scenes and the restore is manual.
*   **Rationale:** A trap for the next run.
*   ***AI Suggestion:*** DECLINE (code), PROPOSE FIX (note)
*   ***Justification:*** Changing the builder is a separate change. Document the step as part of Issue 13.
*   ***Proposed Edit:***
    *   Location: plan, scene build step
    *   Change: Name the 12 scenes (the eight city operation scenes plus `isometric_operative`, `neo_kyoto` and two more shown in `git status` after a build) and the restore command; list "make `BuildAll` build only requested scenes" as follow-up.

### [Issue 19] [style, codebase-details, critic] - Severity: Nit
*   **Affected Scope:** various
*   **Discrepancy Description:** Mixed path forms in the reading list; doc comments in the new level classes use lowercase starts and British spelling ("defence"); `docs/OPEN_ITEMS.md` not in the list; "full suite not run" is a status, not a risk; translations: say they are machine-written and unchecked; known gaps need an owner.
*   **Rationale:** Polish.
*   ***AI Suggestion:*** DECLINE for the class comments and `OPEN_ITEMS.md` (not part of this change), PROPOSE FIX for the rest (done inside Issues 11 to 13)
*   ***Justification:*** The spelling and wording nits are low value; the rest folds into the rewrite.
*   ***Proposed Edit:***
    *   Location: note
    *   Change: Use full repo-relative paths; move the test-run status next to the tests.

## Counts
Issues: 19. PROPOSE FIX: 14 (some also with a CONTEST or DECLINE part). CONTEST: 3 (Issues 4 code part, 8, 15). ESCALATE: 2 (Issues 7 instruction files, 16). DECLINE: 2 parts (Issues 18, 19).
