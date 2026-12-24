extends Node
## Autoload "GameAchievements" (the EOSG plugin already has a class called Achievements): the game's 13 achievements and 6 stats (docs/EOS_ACHIEVEMENTS_PROPOSAL.md).
## Game code calls the event methods below; [AchievementRules] decides what unlocks; the result is kept in a
## local file ([code]user://saves/local/achievements.json[/code]) and passed to Epic Online Services through
## [EosBackend] when it connects.
##
## Saves stay local and nothing here is required: with no EOS plugin, no network, a headless run or a
## missing plugin, the achievements are still counted and stored locally and the game is unaffected.
## Autoload scripts cannot have a class_name, so there is none.
##
## It owns the only EOS connection, so account sign-in and the signed-in player's cloud saves ([CloudSync])
## are run from here too.

## Emitted once for each newly unlocked achievement id (a later toast or banner can listen).
signal achievement_unlocked(id: String)
## Emitted when the cloud and this computer first disagree and the player has to choose.
signal cloud_conflict

const FILE_PATH := "user://saves/local/achievements.json"
## How often play time is added and stats are reported, in seconds.
const TICK_SECONDS := 30.0
const CLOUD_STATE_PATH := "user://saves/local/cloud.json"
## With nothing changed here, the cloud is still looked at every this many ticks.
const CLOUD_CHECK_TICKS := 10

var rules := AchievementRules.new()
## True when damage was taken since the current mission scene started; read by [method mission_cleared].
var damage_taken := false

## False in headless runs (tests, servers), so they neither read nor write the player's real file.
var _persist := true
## The EOS connection, or null when it was never started (tests, headless runs).
var _backend: RefCounted = null
var _connected := false
var _flushing := false
## Set when something new arrives while a flush is running, so the flush makes another pass.
var _dirty := false
## Unlocks not yet accepted by EOS in this run.
var _pending: Array[String] = []
## Stat totals EOS has already been given; only the increase is sent. Saved with the achievements.
var _stats_sent := {}
var _tick := 0.0
var _path := FILE_PATH
var _cloud_state_path := CLOUD_STATE_PATH
## Null until a signed-in player's first sync.
var _cloud: CloudSync = null
var _signed_in := false
var _cloud_ticks := 0


## Loads the saved state, then starts EOS unless this is a headless run (tests, servers).
func _ready() -> void:
	_persist = DisplayServer.get_name() != "headless"
	if _persist:
		load_file()
		start_backend(EosBackend.new())


## Adds play time and reports it every [constant TICK_SECONDS]. Time spent in menus counts too, which matches
## "total playtime" for the game as a whole.
func _process(delta: float) -> void:
	rules.add_playtime(delta)
	_tick += delta
	if _tick >= TICK_SECONDS:
		_tick = 0.0
		save_file()
		_flush()
		_cloud_tick()


## Saves on quit so the last seconds of play time are kept.
func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_CLOSE_REQUEST or what == NOTIFICATION_PREDELETE:
		save_file()


## Connects the backend, then sends what was earned in earlier sessions. Unlocking twice is harmless in EOS.
## [param backend] is replaceable so tests can use a fake with the same three async methods.
func start_backend(backend: RefCounted) -> void:
	_backend = backend
	_connected = false
	_pending.clear()
	for id in rules.unlocked:
		_pending.append(id)
	_connected = await _backend.connect_async()
	if _connected:
		await _flush()
		if _backend.has_method("linked_providers_async"):
			await linked_providers_async()
			await sync_cloud_async()


## Uploads soon after a change here, and now and then looks for a change from another computer.
func _cloud_tick() -> void:
	if not _signed_in:
		return
	_cloud_ticks += 1
	if _cloud == null or _cloud_ticks >= CLOUD_CHECK_TICKS or _cloud.local_changed(_backend.player_id()):
		_cloud_ticks = 0
		sync_cloud_async()


## Syncs the signed-in player's saves. Returns a [enum CloudSync.Result], or -1 for a guest or when offline.
## The saves are only replaced while a menu is open.
func sync_cloud_async() -> int:
	var store := SaveStore.current() as LocalSaveStore
	if not _connected or not _signed_in or store == null:
		return -1
	if _cloud == null:
		_cloud = CloudSync.new(store, _backend, _cloud_state_path)
	var asked := not _cloud.conflict.is_empty()
	var scene := get_tree().current_scene
	var in_menu := scene != null and scene.scene_file_path.begins_with("res://scenes/main_menu/")
	var result := await _cloud.sync_async(_backend.player_id(), in_menu)
	if result == CloudSync.Result.WAITING:
		# Try again on the next tick: a newer cloud copy is waiting for a menu.
		_cloud_ticks = CLOUD_CHECK_TICKS
	if result == CloudSync.Result.DOWNLOADED:
		SessionManager.load_account()
	elif result == CloudSync.Result.CONFLICT and not asked:
		cloud_conflict.emit()
	return result


## What the player has to choose between (see [member CloudSync.conflict]); empty when nothing.
func conflict() -> Dictionary:
	return {} if _cloud == null or not _signed_in else _cloud.conflict


## Applies the player's choice. Returns a [enum CloudSync.Result].
func resolve_conflict_async(keep_cloud: bool) -> int:
	if _cloud == null or not _signed_in:
		return CloudSync.Result.FAILED
	var result := await _cloud.resolve_async(_backend.player_id(), keep_cloud)
	if result == CloudSync.Result.DOWNLOADED:
		SessionManager.load_account()
	return result


## Waits for a running sync, so that the player is not changed under it.
func _wait_for_cloud() -> void:
	while _cloud != null and _cloud.busy:
		await get_tree().process_frame


## Sends queued unlocks and stat increases. Whatever EOS refuses stays for the next flush.
func _flush() -> void:
	if not _connected:
		return
	if _flushing:
		_dirty = true
		return
	_flushing = true
	_dirty = true
	while _dirty:
		_dirty = false
		for id in _pending.duplicate():
			if await _backend.unlock_async(id):
				_pending.erase(id)
		var stats := rules.stats()
		for stat_name in stats:
			var total := int(stats[stat_name])
			var delta := total - int(_stats_sent.get(stat_name, 0))
			if delta > 0 and await _backend.ingest_async(stat_name, delta):
				_stats_sent[stat_name] = total
				save_file()
	_flushing = false


## True once EOS is connected, which account sign-in needs.
func online() -> bool:
	return _connected


## The accounts ("google", "amazon") this player is signed in with.
func linked_providers_async() -> Array[String]:
	if not _connected:
		return []
	var linked: Array[String] = await _backend.linked_providers_async()
	_signed_in = not linked.is_empty()
	return linked


## Signs in with a provider's token; returns an [enum EosBackend.SignIn]. When this device moved to another
## player, unlocks are sent again (harmless if held) and only later stat increases are sent, because the
## account's totals already exist and EOS adds what it is given.
func sign_in_async(provider: String, token: String) -> int:
	if not _connected:
		return EosBackend.SignIn.FAILED
	await _wait_for_cloud()
	var outcome: int = await _backend.sign_in_async(provider, token)
	if outcome == EosBackend.SignIn.SWITCHED:
		var stats := rules.stats()
		for stat_name in stats:
			_stats_sent[stat_name] = int(stats[stat_name])
		save_file()
		for id in rules.unlocked:
			if not _pending.has(id):
				_pending.append(id)
		_flush()
	return outcome


## Signs out to a new guest. Returns true when it worked.
func sign_out_async() -> bool:
	if not _connected:
		return false
	await _wait_for_cloud()
	if not await _backend.sign_out_async():
		return false
	# The next account starts from its own comparison.
	_signed_in = false
	_cloud = null
	return true


## Account deletion: deletes the cloud save, signs out to a new guest and, with [param erase_local], erases
## this computer's saves and achievements. Returns the deleted player's id, which the deletion request needs
## (EOS lets only the developer remove the player record itself), or "" when it did not finish.
func delete_account_async(erase_local: bool) -> String:
	if not _connected or not _signed_in:
		return ""
	await _wait_for_cloud()
	var player: String = _backend.player_id()
	# Off first, so that no timed sync uploads the save again.
	_signed_in = false
	_cloud = null
	if not await _backend.delete_cloud_async():
		_signed_in = true
		return ""
	CloudSync.forget(_cloud_state_path)
	if not await _backend.sign_out_async():
		return ""
	if erase_local:
		_erase_local()
	return player


## Erases the saves and achievements kept on this computer.
func _erase_local() -> void:
	var store := SaveStore.current() as LocalSaveStore
	if store != null:
		store.wipe()
		SessionManager.current_session_id = -1
		SessionManager.current_session_data = {}
		SessionManager.load_account()
	rules = AchievementRules.new()
	_stats_sent = {}
	_pending.clear()
	save_file()


## A new mission scene started: damage tracking for the flawless achievement begins again.
func run_started() -> void:
	damage_taken = false


## The player took damage that was not blocked.
func player_damaged() -> void:
	damage_taken = true


## An enemy was defeated.
func enemy_defeated() -> void:
	_apply(rules.enemy_defeated())


## A boss was defeated; [param boss] is the boss node (its script class name identifies it).
func boss_defeated(boss: Object) -> void:
	var script: Script = boss.get_script()
	_apply(rules.boss_defeated(script.get_global_name() if script != null else ""))
	_flush()


## Cyber Shogun's parry deflected an attack.
func parry_landed() -> void:
	_apply(rules.parry_landed())


## A dash was performed by [param operative]; only Mirage Blade's count.
func dashed(operative: String) -> void:
	if operative == "Mirage Blade":
		_apply(rules.mirage_dashed())


## A campaign mission was settled and saved. Operative and city counts are read from the game's own rules here, so
## every unlock path is covered.
func mission_cleared(mission: int) -> void:
	# The squad a player has when the next mission starts includes this mission's recruit.
	var roster := OperativeRoster.for_level_start(mission + 1)
	var recruited := func(name: String) -> bool: return roster.is_unlocked(name)
	var operatives := roster.unlocked().size()
	var cities := 0
	var far := 0
	for city: WorldDefinition in CityRegistry.all():
		if city == WorldCatalog.definition() or not CityRegistry.is_open(city, recruited, mission):
			continue
		cities += 1
		if AchievementRules.FAR_CITY_IDS.has(city.id):
			far += 1
	_apply(rules.mission_cleared(mission, not damage_taken, operatives, cities, far))
	_flush()
	save_file()


## Records and forwards new unlocks.
func _apply(newly: Array[String]) -> void:
	for id in newly:
		achievement_unlocked.emit(id)
		_pending.append(id)
	if not newly.is_empty():
		save_file()
		_flush()


## Writes the local file; a write failure is ignored (the counters are not worth interrupting play).
func save_file() -> void:
	if not _persist:
		return
	DirAccess.make_dir_recursive_absolute(_path.get_base_dir())
	var file := FileAccess.open(_path, FileAccess.WRITE)
	if file != null:
		var data := rules.to_dict()
		data["stats_sent"] = _stats_sent
		file.store_string(JSON.stringify(data))


## Reads the local file; a missing or damaged file leaves fresh state.
func load_file() -> void:
	if not _persist or not FileAccess.file_exists(_path):
		return
	var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(_path))
	rules = AchievementRules.from_dict(data)
	_stats_sent = {}
	if data is Dictionary and data.get("stats_sent") is Dictionary:
		for stat_name in data["stats_sent"]:
			_stats_sent[str(stat_name)] = int(data["stats_sent"][stat_name])


## Points the autoload at another file and resets state; tests use this so they never touch real progress.
func use_file_for_tests(path: String) -> void:
	_path = path
	_cloud_state_path = path.get_base_dir().path_join("cloud.json")
	_persist = true
	rules = AchievementRules.new()
	_stats_sent = {}
	_pending.clear()
	_backend = null
	_connected = false
	damage_taken = false
