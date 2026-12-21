extends Node
## Autoload "Achievements": the game's 13 achievements and 6 stats (docs/EOS_ACHIEVEMENTS_PROPOSAL.md).
## Game code calls the event methods below; [AchievementRules] decides what unlocks; the result is kept in a
## local file ([code]user://saves/local/achievements.json[/code]) and passed to Epic Online Services through the
## C# node [code]scripts/eos/EosService.cs[/code] when it is available.
##
## Saves stay local and nothing here is required: with no EOS plugin, no network, a headless run or a
## missing C# build, the achievements are still counted and stored locally and the game is unaffected.
## Autoload scripts cannot have a class_name, so there is none.

## Emitted once for each newly unlocked achievement id (a later toast or banner can listen).
signal achievement_unlocked(id: String)

const FILE_PATH := "user://saves/local/achievements.json"
## Where the C# build writes the game assembly; EosService can load only when this file exists.
const ASSEMBLY_PATH := "res://.godot/mono/temp/bin/Debug/AxiomForce.dll"
const EOS_SCRIPT := "res://scripts/eos/EosService.cs"
## How often play time is added and stats are reported, in seconds.
const TICK_SECONDS := 30.0

var rules := AchievementRules.new()
## True when damage was taken since the current mission scene started; read by [method mission_cleared].
var damage_taken := false

## False in headless runs (tests, servers), so they neither read nor write the player's real file.
var _persist := true
var _eos: Node = null
var _tick := 0.0
var _path := FILE_PATH


## Loads the saved state, then starts EOS unless this is a headless run (tests, servers).
func _ready() -> void:
	_persist = DisplayServer.get_name() != "headless"
	if _persist:
		load_file()
		_start_eos()


## Adds play time and reports it every [constant TICK_SECONDS]. Time spent in menus counts too, which matches
## "total playtime" for the game as a whole.
func _process(delta: float) -> void:
	rules.add_playtime(delta)
	_tick += delta
	if _tick >= TICK_SECONDS:
		_tick = 0.0
		save_file()
		_report_stats()


## Saves on quit so the last seconds of play time are kept.
func _notification(what: int) -> void:
	if what == NOTIFICATION_WM_CLOSE_REQUEST or what == NOTIFICATION_PREDELETE:
		save_file()


## Creates the C# EOS node when the build exists. Every failure is only a log line.
func _start_eos() -> void:
	if not FileAccess.file_exists(ASSEMBLY_PATH) or not ResourceLoader.exists(EOS_SCRIPT):
		print("Achievements: EOS code not built, counting locally only.")
		return
	var script: Script = load(EOS_SCRIPT)
	if script == null:
		return
	_eos = script.new()
	if _eos == null:
		return
	add_child(_eos)
	_eos.call("Start")
	# Send what was earned in earlier sessions that EOS has not seen.
	for id in rules.unlocked:
		_eos.call("Unlock", id)
	_report_stats()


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
	_report_stats()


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
	_report_stats()
	save_file()


## Records and forwards new unlocks.
func _apply(newly: Array[String]) -> void:
	for id in newly:
		achievement_unlocked.emit(id)
		if _eos != null:
			_eos.call("Unlock", id)
	if not newly.is_empty():
		save_file()


## Sends the six stat totals to EOS (it keeps only the highest, and queues them while offline).
func _report_stats() -> void:
	if _eos == null:
		return
	var stats := rules.stats()
	for name in stats:
		_eos.call("ReportStat", name, stats[name])


## Writes the local file; a write failure is ignored (the counters are not worth interrupting play).
func save_file() -> void:
	if not _persist:
		return
	DirAccess.make_dir_recursive_absolute(_path.get_base_dir())
	var file := FileAccess.open(_path, FileAccess.WRITE)
	if file != null:
		file.store_string(JSON.stringify(rules.to_dict()))


## Reads the local file; a missing or damaged file leaves fresh state.
func load_file() -> void:
	if not _persist or not FileAccess.file_exists(_path):
		return
	rules = AchievementRules.from_dict(JSON.parse_string(FileAccess.get_file_as_string(_path)))


## Points the autoload at another file and resets state; tests use this so they never touch real progress.
func use_file_for_tests(path: String) -> void:
	_path = path
	_persist = true
	rules = AchievementRules.new()
	damage_taken = false
