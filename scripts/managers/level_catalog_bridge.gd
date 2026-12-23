## Instance-call facade over the static `LevelCatalog`, `CampaignProgress`, `OperativeRoster` and
## `WorldNavigation` (`count`, `scene_path`, `title`, `prepare_mission`, operative queries), used by the
## level-selection screen and the tests as `load("res://scripts/managers/level_catalog_bridge.gd").new()`.
## It has no `class_name` so it cannot clash with the C# class of the same name while that still exists.
extends RefCounted


## Number of playable missions.
func count() -> int:
	return LevelCatalog.count()


## Scene path for a mission number (clamped into range).
func scene_path(number: int) -> String:
	return LevelCatalog.scene_path(number)


## Display title for a mission number (clamped into range).
func title(number: int) -> String:
	return str(LevelCatalog.get_entry(number).get("title", ""))


## Rebuilds the squad for a mission about to be launched from a menu, syncing `Global`.
func prepare_mission(number: int) -> void:
	CampaignProgress.prepare_mission(number)


## Adds an operative to the live squad (as a story recruit beat does); true only the first time.
func unlock_operative(operative: String) -> bool:
	return OperativeRoster.current().unlock(operative)


## True when the operative has joined the live squad.
func is_operative_unlocked(operative: String) -> bool:
	return OperativeRoster.current().is_unlocked(operative)


## Display name of the operative currently being controlled.
func active_operative() -> String:
	return OperativeRoster.current().active


## How many operatives the live squad contains.
func unlocked_count() -> int:
	return OperativeRoster.current().unlocked().size()


## Routes a mission card through the world entrance logic, as the level-selection screen does.
func select_entrance(owner: Node, number: int) -> void:
	await WorldNavigation.select_entrance(owner, number)
