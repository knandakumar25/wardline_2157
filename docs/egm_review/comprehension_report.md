# Goldfish Review Report: Stage 6 (Comprehension Test)

**Target:** `docs/egm_review/side_missions_design.md` (FeatureRange 1-36, DetailedRange 37-73)

Reviewer `egm-comprehension` ran as a general-purpose subagent that read its persona file and only the target document (no code). Status: completed.

## What this proposes
The document describes an uncommitted change that adds 6 optional "side mission" levels to the game. Four are Los Angeles operations taken from an existing catalog, and two are second operations in Beirut and the Xelthara Mothership. All 6 reuse one existing level template (`BeaconOperationMission`). The player can start them from open-world terminals or from a new "Side missions" panel on the mission select screen. Finishing one pays a reward once (receipt token) and saves the clear to the owning city's record. Story progress is untouched. The change also fixes two defects, restricts exports to Windows only, and adds five translated UI strings.

## How the existing system works, per this document
The game has a 12-mission story. After Mission 1 it has an open world of cities. Each city has "operations": short side-scrolling levels launched from a terminal, built from one template (climb, destroy the control beacon, reach the exit). Ten places had one operation each. Los Angeles had 16 catalog entries with no scenes. Before the change, finishing an operation never paid its reward and always saved the clear into the Los Angeles record. Saves are slot-based, with one record per city. The Los Angeles record also stores `CurrentCity`, which is where the world resumes.

## Blocker
None. A paraphrase of every section was possible.

## Major
1. **Lines 20-23, list rules.** "Place is open" (late-game after Mission 12, operative-locked once that operative joined) and "visited (its save record exists)" are separate rules, never connected or named as ANDed. A place can be open but unlisted. "Never offered" in the known gaps mixes this with unbuilt operations. It is unclear whether a terminal works in a place the player has not visited.
2. **Line 22, "the existing limit stays".** The repeat-credit limit is never stated; "a small number of credits" is vague. Give the number or its source.
3. **Line 22, "receipt token".** Not defined: who issues it, where it is stored, how a retry is detected. Line 49 passes `token` without saying where it comes from.
4. **Line 46, "home record".** `SideMissionList.Entries(homeRecord, ...)` uses "home" undefined. The note never says the Los Angeles record doubles as the master record that stores `CurrentCity` for all cities.
5. **Line 46, `Phase14Scenes.BuildAll` rewrites 12 existing scenes.** The note does not say why, whether it is a bug, or whether the next run will do it again.
6. **Line 13, "chosen at random".** Unclear whether the owner picked arbitrarily or a random function ran, and whether the choice is final.

## Nit
1. Line 3: "unrelated Editor churn" is undefined beyond the four named items.
2. "Operations", "side missions" and "levels" are used interchangeably; define the mapping once.
3. Line 40: `HubPoint(district, 0, 60)` and "district hub" are not explained.
4. Line 40: the `Family` field of `OperationSpec` is not explained.
5. Line 43: where the `app://` scene path scheme is resolved is not said.
6. Line 49: `activeOperative` and `OperationReward` are not defined.
7. Line 27: the 17 languages are not named.
8. Line 34 ("preview mode ... not covered by the list") repeats and appears to contradict line 25 (the panel shows an empty-list line).
9. Line 67: it is not said which of the listed test classes cover the reward and save fix.
