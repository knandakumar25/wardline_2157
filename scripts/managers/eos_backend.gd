class_name EosBackend
extends RefCounted
## The only code that talks to Epic Online Services, through the EOSG plugin (addons/epic-online-services-godot).
## It signs in silently with a Device ID (no Epic account, no screen), unlocks achievements and ingests stat
## increases. No cloud saves, leaderboards or presence.
##
## The ids and client secret come from a git-ignored ConfigFile, [code]eos_config.cfg[/code] (see
## docs/EOS_PLAN.md), never from Project Settings, which are committed to a public repository. Without the file,
## the plugin or a network, every call returns false and the game carries on. The plugin is reached through
## its autoload nodes by path, so this script still compiles when the plugin is absent.

## Looked up in this order: a player or developer override, then the file packed with the game.
const CONFIG_PATHS: Array[String] = ["user://eos_config.cfg", "res://eos_config.cfg"]
const CREDENTIALS_SCRIPT := "res://addons/epic-online-services-godot/heos/hcredentials.gd"
const REQUIRED_KEYS: Array[String] = ["product_id", "sandbox_id", "deployment_id", "client_id", "client_secret"]
## Shown by EOS for this player; the game has no names or accounts.
const DISPLAY_NAME := "Player"


## Returns the first complete [code][eos][/code] section among [param paths], or an empty dictionary.
static func read_config(paths: Array[String] = CONFIG_PATHS) -> Dictionary:
	for path in paths:
		var file := ConfigFile.new()
		if file.load(path) != OK:
			continue
		var values := {}
		for key in REQUIRED_KEYS:
			values[key] = str(file.get_value("eos", key, "")).strip_edges()
		if values.values().all(func(value: String) -> bool: return not value.is_empty()):
			return values
		print("EOS: %s is missing a value." % path)
	return {}


## Sets up the platform and logs in with this device's id. Returns true when connected.
func connect_async() -> bool:
	var platform := _node("HPlatform")
	var auth := _node("HAuth")
	if platform == null or auth == null or not ResourceLoader.exists(CREDENTIALS_SCRIPT):
		print("EOS: plugin not available, playing offline.")
		return false
	var config := read_config()
	if config.is_empty():
		print("EOS: no complete eos_config.cfg, playing offline.")
		return false
	var credentials: RefCounted = load(CREDENTIALS_SCRIPT).new()
	credentials.set("product_name", str(ProjectSettings.get_setting("application/config/name", "Wardline 2157")))
	credentials.set("product_version", "1.0")
	for key in REQUIRED_KEYS:
		credentials.set(key, config[key])
	if not await platform.call("setup_eos_async", credentials):
		return false
	return await auth.call("login_anonymous_async", DISPLAY_NAME)


## Unlocks one achievement. Returns true when EOS accepted it.
func unlock_async(achievement_id: String) -> bool:
	var achievements := _node("HAchievements")
	return achievements != null and await achievements.call("unlock_achievement_async", achievement_id)


## Adds [param amount] to a stat (define every stat with SUM aggregation). Returns true when EOS accepted it.
func ingest_async(stat_name: String, amount: int) -> bool:
	var stats := _node("HStats")
	return stats != null and await stats.call("ingest_stat_async", stat_name, amount)


## A plugin autoload by name, or null.
func _node(node_name: String) -> Node:
	var tree := Engine.get_main_loop() as SceneTree
	return tree.root.get_node_or_null(node_name) if tree != null else null
