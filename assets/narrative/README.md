# Narrative data

The game is English only. `NarrativeManager` loads `english.json` from this folder.

`levels` is keyed by level number. Each entry has a title, arc, setting, objective, solo monologues, a dialogue status and a `dialogue` list:

```json
{ "speaker": "Character Name", "type": "spoken", "text": "..." }
```

`type` values: `internal`, `spoken`, `radio`, `vo`, `combat`, `action_prompt`, `title_card`, `phase_header`, `mission_complete`.
