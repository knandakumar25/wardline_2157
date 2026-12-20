# Open world expansion: three new cities and the Xelthara Mothership

Status: built on 2026-12-18 (see "What was built" at the end). The text above is the original spec. Owner decisions so far: new cities only; the mothership is reached from the Skyport and opens only after the campaign ends.

## Decisions taken

- **Three new cities:** Rio de Janeiro, Reykjavik and Sydney. They add South America, northern Europe and Australia. The seven existing cities cover North America, Japan, India, Hawaii, the Gulf, West Africa and Lebanon.
- **Opening rule:** all three open when the campaign is complete, meaning mission 12 ("Judgment Day") is cleared. The owner said "16", but the campaign has 12 missions and `LevelCatalog.Count` is 12. Level 16 exists only as story text. This spec uses mission 12 and needs the owner to confirm.
- **Mothership:** a fourth destination in the Skyport travel list, opened by the same rule. It is a late-game district with its own map, not a flyable hub and not a city with a safehouse.
- **Art source:** image-AI tool as a second source next to SpriteCook, as the owner confirmed.

## What a city needs

Each city is one `CitySpec` file under `Scripts/Core/world/cities/`, registered in `CityRegistry.All`. `CityBuilder` supplies the layout.

- Four districts, each with two landmarks (one built, one scenic).
- Eight residents and eight quests (two per district). Quest, resident and interior IDs must be unique across all cities, so each city uses its own prefix: `rio`, `rey`, `syd`.
- One safehouse and one operation (infiltration scene).
- Art in `assets/world/<city>/`: 8 module images and 8 landmark images, all 384 x 384 (the size used by Dubai; check against `art_regeneration.json` before generating).

## The unlock problem

`UnlockOperative` ties each existing city to one of the six operatives. A new city has no operative. Two ways to unlock them:

1. A new nullable field, for example `UnlockAfterMission`, set to 12 on these cities. Older saves that already finished mission 12 would see them at once.
2. Reuse `UnlockOperative` with a made-up name. This breaks the roster checks and is not recommended.

Plan: option 1. Weakest point: it changes `WorldDefinition` and every place that reads `IsOpen`, so tests for `CityRegistry.IsOpen` must cover both rules.

## City outlines (story only; names are real, buildings, people and events are invented)

### Rio de Janeiro (`rio`)
- Districts: Favela Heights (urban), Guanabara Port (urban, docks), Tijuca Forest (jungle, not urban), Copacabana Strip (urban, coast on the south edge).
- Themes: a hillside community keeping its own power grid, a port with unlisted cargo, a forest relay hidden in the canopy, a beachfront broadcast tower.
- Operation: "The Cable Car Station" (infiltration).

### Reykjavik (`rey`)
- Districts: Harbour Quarter (urban, sea on the north edge), Geothermal Fields (steam and rock, not urban), Hallgrimur Heights (urban), Lava Plain (barren, not urban).
- Themes: a geothermal plant held by the occupation, ferry crossings, a data vault under the lava.
- Operation: "The Steam Works" (infiltration).

### Sydney (`syd`)
- Districts: Harbour Bridge Quarter (urban, sea on the east edge), Western Suburbs (urban), Blue Mountains Ridge (forest, not urban), Botany Bay Docks (urban, industrial).
- Themes: a bridge control room, a bushfire warning network, a bay terminal.
- Operation: "The Cockle Bay Terminal" (infiltration).

Each outline still needs eight residents, eight quests and greetings written in `PersonSpec` and `QuestSpec` form. That is about 70 lines of story text per city and comes after you review this outline.

## The Xelthara Mothership

- Source text: the Xelthara Mothership and the Collective Will appear in the narrative files. The old `LEVEL_16_*` lines that described the Singularity Engine chamber were removed on 2026-12-18.
- Form: one `WorldDefinition` with four decks as districts, no residents trading or sleeping (nobody lives there). Combat and quests only, with a Skyport arrival point.
- Weakest point: `CityBuilder` assumes residents, a safehouse and a living layout. The mothership is a different kind of place, so it needs either a new builder or a small set of options on the existing one. This is the largest code risk in the plan.
- Contents: eight quests (two per deck), the final one tied to the Collective Will. Residents are captured crew or rebels, up to four.
- Needs its own art folder: 8 modules, 8 landmarks, plus a deck backdrop.
- Open question for the owner: does a quest here change the campaign ending, or is it optional endgame content only? This spec assumes optional.

## Art plan with image-AI tool

- First check `image-AI tool models` for a pixel-art capable model and record what exists. Not yet confirmed.
- `image-AI tool quote` prices each image for free. No `image-AI tool generate` runs before the owner approves the list and total cost.
- Count: 4 places x 16 images = 64 images, plus one deck backdrop for the mothership. Add a sample test of one image per place before the full batch.
- Each image is checked with `tools/assets/audit_images.py` and `tools/assets/compare_images.py` against the existing city art, so the new places match the pixel-art style.
- Record each asset ID in `spritecook-assets.json` (or a image-AI tool record next to it).

## Risks and stress tests

- **Style drift.** Two art sources can look different. The sample test is the guard. If a sample does not match the pixel art, the plan falls back to SpriteCook for that city.
- **Save safety.** Saves store bare IDs. A reused ID in a new city corrupts progress. A test must assert that all IDs across all cities are unique.
- **Never played by hand.** OPEN_ITEMS says nobody has played the open world. The new cities inherit that gap, so passing tests will not show they are fun or free of bugs.
- **Scope.** Four places with 8 quests each is 32 new quests. If time is short, build Rio first as the pilot and stop for review before the others.
- **Level 16 mismatch.** If the owner meant a future 16-mission campaign, the unlock value changes.

## Next steps

1. Owner reviews this spec and answers: mission 12 versus 16, and mothership quests optional or not.
2. Run the Goldfish review (`egm-review`) on this file and fix what it finds.
3. Price the art with `image-AI tool quote` and bring the list and cost for approval.
4. Pilot city: Rio, sample art, then code and tests.

## What was built (2026-12-18)

- **Code:** `RioCity`, `ReykjavikCity`, `SydneyCity` and `MothershipCity` in `Scripts/Core/world/cities/`, registered in `CityRegistry.All`. Each has 4 districts (the Mothership has 4 decks), 8 residents, 8 quests, a safehouse and one infiltration operation. The Mothership uses `CityBuilder` unchanged, so its "residents" are rebels and captives; it has no sea.
- **Unlock rule:** `WorldDefinition.UnlockAfterMission` (12 on all four) and `CityRegistry.IsOpen(city, isRecruited, missionsCleared)`. The Skyport passes the world record's `Mission`, which mission settlement sets to the last mission finished (reaching a mission does not change it), so the places open when Mission 12 is cleared. `WorldStorage.TravelArrival` copies the highest cleared count into each city record and never lowers it. No save-format change. Limit: the unsaved preview (no campaign slot) starts from the reached mission, so it can open them early.
- **Operations:** four mission classes (`RioCableStationMission`, `ReykjavikSteamWorksMission`, `SydneyBotanyTerminalMission`, `MothershipEngineCoreMission`) and four scenes, registered in build settings through `Phase14Scenes`. Their level layouts are copies of the Dubai pattern with changed platforms; nobody has played them.
- **Art:** 64 images (16 per place) at 384 x 384 in `assets/world/<place>/`, made with image-AI tool (GPT Image 2.6 Flare, 512 px, transparent background) and reduced to the pixel style with a local script. 384 old-engine Credits charged in total (6 each) to organization karthiknk21; the owner chose a 5,000-credit session budget. Asset ids are in `image-ai-assets.json`.
- **Tests:** `AllCitiesTests` now separates operative-opened cities from mission-opened ones; new `MissionCitiesOpenOnlyAtTheirMission`; new `ExpansionArtTests`; scene tests cover the four new scenes.
- **Not done / unverified:** nobody played the new cities or operations by hand; art was checked in contact sheets and by the audit script, not in game; quests are the same four-shape template as the other cities; city names and quest text are English only (no translations); the Mothership's quests are optional and do not change the ending.

## Levels 13 to 16 removed (owner, 2026-12-18)

The campaign has 12 missions. The owner asked to remove the unused text for levels 13 to 16 (`LEVEL_13_*` to `LEVEL_16_*`: title, setting and objective, 12 keys), because no scenes or code exist for them. They were deleted from `Translations - Sheet1.csv`, `source_aliases.json`, `docs/localization/authoring.tsv` and `original_english_catalog.json`; git history has them. The new places unlock when the final mission that exists (`CityBuilder.FinalMission`, 12 today) is cleared.
