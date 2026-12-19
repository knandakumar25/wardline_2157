# Goldfish Review Report: Stage 7 (Critic Review)

**Target:** `docs/egm_review/side_missions_design.md` (FeatureRange, lines 1-36)

## Reviewer Status

| Reviewer | Status |
| --- | --- |
| `egm-design-critic` | completed (did not open `FrontEndSideMissions.cs`, `CityBuilder.cs`, `WorldCatalog.cs`, `WorldContentCatalog.cs`, `export.ps1`) |
| `egm-structural` | completed (layout and sections only; no code opened) |
| `egm-style` | completed (spot-checked `CityOperationMission.cs` only) |

Reviewers ran as general-purpose subagents reading the persona files, not as isolated registered `egm:` agents.

## Blockers

### B1. No alternatives section (structural; design critic rates it Major)
The feature-spec standard fails a spec that proposes one path without rejected options. The note records decisions (6 levels not 26, same template, list plus terminals, `op_{city}_2` ids) but not why, and attributes the rejection of the 26-level option to "the owner" with no link. Needed: Alternatives Considered, with the trade-offs (all 26 levels, new mechanics, terminals only, per-city save versus the Los Angeles record).

### B2. No Risks & Mitigations section (structural)
"Known gaps" lists unverified items only. The risky mechanisms in the Behaviour section are not treated as risks: the receipt token, the resume city set before the level starts, and the unvisited-city check. Failure modes (rejected clear, failed save, clear saved to the wrong city) have no mitigations.

## Major

### M1. A rejected clear strands the player on Retry (design critic)
`CityOperationMission.SaveRewardAsync` counts only `Success` and `AlreadyCommitted` as ok. `PrerequisitesNotMet` ("City has not been visited") and `InvalidOperation` can never succeed on retry, so the panel offers Retry forever (`CityOperationMission.cs` 110-124). The note does not say what happens per status. (Also raised by the inventive catalyst at Stage 5.)

### M2. The resume city is saved before the level starts (design critic)
`LevelCatalogBridge.SelectSideMissionAsync` writes `CurrentCity` before the stale-selection check (`LevelCatalogBridge.cs` 93-103). A stale selection, a crash or quitting mid-level leaves the resume city changed. "After the level the player returns to the open world in that city" holds only if the level finishes. (Also raised at Stage 5.)

### M3. Unreadable save records are treated as "never visited" (design critic)
`WorldStorage.LoadAllRecordsAsync` catches `InvalidOperationException` and returns null (`WorldSave.cs` 207, 211). A corrupt Los Angeles record hides the whole list; a corrupt city record hides that city. The empty-list line shows for both "nothing unlocked" and "save damaged". (Also raised at Stage 5.)

### M4. Windows-only export is unrelated and unexplained (design critic, structural, style)
No rationale or owner decision in the note; `BuildScript.PerformBuild` now throws for any non-Windows target; it sits inside "Behaviour" next to gameplay and translations. Record the decision or split it out. (Also raised at Stage 5.)

### M5. Stale list at selection time (design critic)
The list is read once when the panel opens. Selection checks only account and slot identity, not whether the level is still startable.

### M6. No Goals & Non-Goals section (structural)
Goals, non-goals and decisions are mixed under "What the owner decided".

### M7. Undefined terms and uncalibrated absolutes (style)
"Receipt token", "the existing limit", "the record" are undefined. "Never paid" and "always saved to Los Angeles" give no evidence. "A retry cannot pay twice" holds only within one run (the token is a per-run GUID). "Chosen at random" reads like runtime randomness.

### M8. Known gaps are duplicated, hedged or contradictory (style, design critic)
Lines 31-35 repeat line 13 and line 25, and "no manual play" is not stated apart from the passed tests. The note should say what is untested: the populated list, row selection, the resume-city save and the reward fix in real play.

### M9. Problem statement and architecture placement (structural)
The two real defects are buried in a second paragraph; the feature section has no components or data-flow summary; the changed-file list is a forward reference.

## Nit
- The note says the change does not touch story progress, but a clear changes the shared Sparks and credits (economy, not mission progress).
- `AlreadyCommitted` shows no reward text; past the repeat limit the panel shows "Earned 0 Sparks, 0 Credits".
- State the repeat limit and amount; "once" is ambiguous (per slot or per run).
- "Operations", "side missions", "levels" are used interchangeably; define once.
- Name `BeaconOperationMission` on first mention; "16 operations" means catalog entries, not scenes.
- The numbers 26, 16, 12 and 10 are never reconciled.
- Say whether the 17 translations were machine-written and who checks them.
- "Each has a terminal in the open world" lacks a reference; the list rule restates `CityRegistry.IsOpen` and will drift.
- "Full test suite not run" is a process status, not a gap.
- Known gaps need an owner and exit criteria (what counts as "hand-played").
