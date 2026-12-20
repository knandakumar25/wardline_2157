class_name CampaignProgress
extends RefCounted
## Glue between the campaign rules (LevelCatalog, OperativeRoster) and the engine-side state: the
## Global autoload (active operative, highest unlocked level) and SessionManager saves. Every entry
## point that starts a mission goes through here so the squad is always rebuilt from progress.
## Port of CampaignProgress.cs; the account store is synchronous, so nothing here is async.


## The Global autoload, or null when running without it (pure tests).
static func _global() -> Node:
	var tree := Engine.get_main_loop() as SceneTree
	return tree.root.get_node_or_null("Global") if tree != null else null


## Starts a brand-new campaign: creates the save with the starter operative, resets progress to
## mission 1 and rebuilds the roster. Returns the new session id (non-positive when saving failed;
## the menu must stay open).
static func start_new_campaign() -> int:
	var tree := Engine.get_main_loop() as SceneTree
	var sessions: Node = tree.root.get_node_or_null("SessionManager") if tree != null else null
	var id: int = sessions.create_new_session(OperativeRoster.STARTER) if sessions != null else -1
	if id <= 0:
		return id
	# Reset runtime progress only after the account's save service has created the new campaign.
	var global := _global()
	if global != null:
		global.set("unlocked_levels", 1)
		global.set("selected_character", OperativeRoster.STARTER)
	prepare_mission(1)
	return id


## Rebuilds the squad for the start of [param mission] and syncs Global. Call before loading any
## mission from the menus. [param preferred_operative] (for example the saved character) is honoured
## only if unlocked; "" falls back to the operative picked on the roster screen.
static func prepare_mission(mission: int, preferred_operative: String = "") -> OperativeRoster:
	var level := LevelCatalog.clamp_number(mission)
	var roster := OperativeRoster.begin_level(level)
	var global := _global()
	if preferred_operative.is_empty() and global != null:
		preferred_operative = str(global.get("selected_character"))
	if not preferred_operative.strip_edges().is_empty():
		roster.set_active(preferred_operative)
	if global != null:
		global.set("selected_character", roster.active)
		# Progress is "highest mission reached"; never lower it (replaying mission 1 must not re-lock mission 3).
		if level > int(global.get("unlocked_levels")):
			global.set("unlocked_levels", level)
	return roster


## Settles the account save, then applies runtime unlocks. Direct scene play without a campaign may
## navigate; failed active-campaign saves keep forward actions disabled.
static func complete_mission(completed_mission: int, points: int, run_token: String, session_id: int) -> CampaignSettlement.CompletionSaveResult:
	var global := _global()
	var operative: String = str(global.get("selected_character")) if global != null else OperativeRoster.current().active
	var result := CampaignSettlement.save(session_id, completed_mission, points, run_token, null, operative)
	if result.status != CampaignSettlement.CompletionSaveStatus.FAILED and LevelCatalog.has_next(completed_mission) and global != null:
		global.call("unlock_next_level", completed_mission)
	return result
