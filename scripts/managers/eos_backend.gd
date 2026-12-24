class_name EosBackend
extends RefCounted
## The only code that talks to Epic Online Services, through the EOSG plugin (addons/epic-online-services-godot).
## It signs in silently with a Device ID (no Epic account, no screen), unlocks achievements and ingests stat
## increases. It can also tie a Google or Amazon account to that player
## (scripts/managers/eos_account.gd). Signed-in players' saves go to Player Data Storage (scripts/managers/cloud_sync.gd). No
## leaderboards or presence.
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


## What [method sign_in_async] returns; the same order as the outcomes in eos_account.gd.
enum SignIn { LINKED, SWITCHED, OTHER_PLAYER, FAILED }

const ACCOUNT_SCRIPT := "res://scripts/managers/eos_account.gd"

## The account steps, loaded once the plugin is known to be present.
var _account: RefCounted = null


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


## The cloud save key from the first config that has one; "" turns cloud saves off.
static func read_encryption_key(paths: Array[String] = CONFIG_PATHS) -> String:
	for path in paths:
		var file := ConfigFile.new()
		if file.load(path) == OK:
			var key := str(file.get_value("eos", "encryption_key", "")).strip_edges()
			if not key.is_empty():
				return key
	return ""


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
	# Without it the SDK gives no cloud storage; everything else still works.
	credentials.set("encryption_key", read_encryption_key())
	if not await platform.call("setup_eos_async", credentials):
		return false
	return await auth.call("login_anonymous_async", DISPLAY_NAME)


## The accounts ("google", "amazon") linked to this player; empty for a guest or when offline.
func linked_providers_async() -> Array[String]:
	var account := _account_steps()
	if account == null:
		return []
	return await account.call("linked_providers_async")


## Ties the account behind [param token] to this player, or moves this device to the account's player.
func sign_in_async(provider: String, token: String) -> SignIn:
	var account := _account_steps()
	if account == null:
		return SignIn.FAILED
	return await account.call("sign_in_async", provider, token)


## Starts a new guest on this device. Returns true when it worked.
func sign_out_async() -> bool:
	var account := _account_steps()
	return account != null and await account.call("sign_out_async")


## The logged-in EOS player, or "".
func player_id() -> String:
	var account := _account_steps()
	return "" if account == null else str(account.call("player_id"))


## The player's cloud save: {"ok": bool, "text": String}.
func load_cloud_async() -> Dictionary:
	var account := _account_steps()
	if account == null:
		return {"ok": false, "text": ""}
	return await account.call("load_cloud_async")


## Writes the player's cloud save. Returns true when EOS accepted it.
func save_cloud_async(text: String) -> bool:
	var account := _account_steps()
	return account != null and await account.call("save_cloud_async", text)


## Deletes the player's cloud save.
func delete_cloud_async() -> bool:
	var account := _account_steps()
	return account != null and await account.call("delete_cloud_async")


## The account script, or null without the plugin.
func _account_steps() -> RefCounted:
	if _account == null and _node("HAuth") != null:
		_account = load(ACCOUNT_SCRIPT).new()
	return _account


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
