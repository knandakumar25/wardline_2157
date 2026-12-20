class_name NeoKyotoWorld
extends Node2D
## Streamed open-world exploration scene (the class keeps its original name for save and scene
## stability). Runs walking, the electric bike, residents, safehouses, the playable quests with
## conversations and combat encounters, local alert states and account save persistence. Scene
## mutations and UI run on the main thread; workers produce data only. Port of NeoKyotoWorld.cs.
##
## Differences from the C# version: saves are synchronous, so the retry gate ([method _run_operation])
## takes a Callable that returns "" on success or an error text; the HUD prompt calls use the
## GDScript InputPromptService autoload (snake_case); State is mutated through copies.

const LoadingScreen := preload("res://scripts/ui/loading_screen.gd")

enum WeatherState { CLEAR, RAIN, FOG, REGIONAL_STORM }

## Active accessibility and gameplay assist profile.
var accessibility: AccessibilityProfile = AccessibilityProfile.default_profile()
## The city currently loaded.
var definition: WorldDefinition = WorldCatalog.definition()
var progress: int = 1
var state: WorldSave = WorldSave.after_mission(1)
var current_alert: WorldAlert.State = WorldAlert.State.NONE
## This world's on-screen touch controls; used by tests.
var touch_controls_node: TouchControls

var _stream: WorldStream = WorldStream.new()
# Unsaved stand-ins for each city's database row, used only by the preview with no campaign.
var _preview_records: Dictionary = {}
var _views: Dictionary = {}
var _markers: Array[Node2D] = []
var _player: ExplorationPlayer
var _origin := Vector3i.ZERO
var _hud: CanvasLayer
var _map_panel: Control
var _map: WorldMap
var _mini: WorldMap
var _status: Label
var _heading: Label
var _hint: Label
var _quest_label: Label
var _map_status: Label
var _map_title: Label
var _layers: OptionButton
var _destinations: ItemList
var _destination_points: Array[WorldPoint] = []
var _destination_stations: Array = []
var _travel: Button
var _retry: Button
var _map_retry: Button
var _retry_operation: Callable
var _busy: bool = true
var _loaded: bool = false
var _map_open: bool = false
var _conversation: WorldConversationPanel
var _encounter: WorldEncounterController
var _combat_label: Label
# One token per quest, so retrying a failed completion can never earn its rewards twice.
var _pending_completions: Dictionary = {}
var _tracked_quest: String = ""
var _toast: String = ""
var _toast_seconds: float = 0.0
var _last_is_day: bool = true
var _autosave: float = 0.0
var _world_time_minutes: float = 0.0
var _session: int = -1
# Re-applies the help-line visibility after the map opens or closes.
var _refresh_world_help: Callable

## The player's position in world metres, as a property so [WorldMap] can read it.
var position_metres: WorldPoint:
	get: return position_metres_value()


## Regional weather on a deterministic 48-minute cycle: 0-24 clear, 24-32 rain, 32-40 fog, 40-48 storm.
static func get_weather_for_time(world_minutes: float) -> WeatherState:
	var cycle := fposmod(world_minutes, 48.0)
	if cycle < 24.0:
		return WeatherState.CLEAR
	if cycle < 32.0:
		return WeatherState.RAIN
	if cycle < 40.0:
		return WeatherState.FOG
	return WeatherState.REGIONAL_STORM


## The current weather from the world simulation time.
func current_weather() -> WeatherState:
	return get_weather_for_time(_world_time_minutes)


## The player's position in world metres (the saved position before the player exists).
func position_metres_value() -> WorldPoint:
	if _player == null:
		return state.position
	return WorldPoint.new(_origin.x * 128 + _player.position.x / 16.0, _origin.y * 128 + _player.position.y / (16.0 * 0.65), _origin.z)


## Number of chunk views currently resident.
func resident_chunks() -> int:
	return _views.size()


## Number of chunks held in the stream cache.
func cached_chunks() -> int:
	return _stream.cache().size()


## Read-only diagnostic snapshot for automated tours and streaming measurements.
func inspection_state() -> Dictionary:
	var p := position_metres_value()
	return {
		"city": definition.id, "x": p.x, "y": p.y, "layer": p.layer,
		"resident": resident_chunks(), "cached": cached_chunks(),
		"busy": _busy, "map_open": _map_open, "progress": progress,
		"waypoint_set": state.waypoint != null,
		"moving_enabled": _player.movement_enabled if _player != null else false,
		"riding_bike": _player.is_riding_bike if _player != null else false,
		"riding_boat": _player.is_riding_boat if _player != null else false,
		"alert_state": _pascal(WorldAlert.State.keys()[current_alert]),
		"world_time": _world_time_minutes,
		"weather": _pascal(WeatherState.keys()[current_weather()]),
		"era": _pascal(DistrictState.DistrictEra.keys()[DistrictState.determine_era(definition.region(p).id, progress)]),
		"accessibility_high_contrast": accessibility.high_contrast_telegraphs,
		"accessibility_parry_scale": accessibility.parry_timing_window_scale,
		"accessibility_puzzle_assist": _pascal(AccessibilityProfile.PuzzleAssistance.keys()[accessibility.puzzle_assist]),
		"reconstruction_tasks_count": EndgameContentCatalog.reconstruction_tasks().size(),
		"remnant_incidents_count": EndgameContentCatalog.remnant_incidents().size(),
		"archive_simulations_count": EndgameContentCatalog.archive_simulations().size(),
		"operation_modifiers_count": EndgameContentCatalog.modifiers().size(),
		"conversation_open": _conversation.is_open() if _conversation != null else false,
		"live_hostiles": _encounter.live_count() if _encounter != null else 0,
		"wave": _encounter.wave_key if _encounter != null else "",
		"health": _player.current_health if _player != null else 0.0,
		"last_toast": _toast,
		"completed_quests": state.completed_quests.size(),
	}


## Turns an enum key such as REGIONAL_STORM into RegionalStorm (the C# ToString form).
static func _pascal(key: String) -> String:
	var out := ""
	for part in key.to_lower().split("_"):
		out += part.capitalize()
	return out


## Moves the player for automated tests. Refused for a real campaign, so it can never alter a save.
func preview_place(x: float, y: float) -> void:
	if _session > 0:
		return
	_encounter.clear()
	_place(WorldPoint.new(x, y))


## Flies to a city for automated tests, without saving. Refused for a real campaign; false if the city is unknown.
func preview_travel(city_id: String) -> bool:
	var city := CityRegistry.by_id(city_id)
	if _session > 0 or city == null or city == definition:
		return false
	_travel_to(city)
	return true


## Sets the world clock for automated tests. Refused for a real campaign.
func preview_set_world_minutes(minutes: float) -> void:
	if _session <= 0:
		_world_time_minutes = minutes


## Spawns one drone for automated tests. False when the budget refuses it or a campaign is running.
func preview_spawn_hostile(x: float, y: float) -> bool:
	return _session <= 0 and _encounter.try_spawn(x, y)


## Marks a prerequisite quest finished for automated tests. Refused for a real campaign.
func preview_complete_quest(quest_id: String) -> void:
	if _session <= 0:
		state = state.with_quest_completed(quest_id, null)


## The saved objective index of a quest, for automated tests.
func objective_index(quest_id: String) -> int:
	return int(state.active_quests.get(quest_id, 0))


## Whether a quest has been completed, for automated tests.
func is_quest_complete(quest_id: String) -> bool:
	return state.completed_quests.has(quest_id)


## Evaluates an operation clear for the UI and GdUnit4 tests: rank, score, credits, reputation, cosmetic.
func evaluate_operation_mastery(operation_id: String, clear_time_seconds: float, target_gold_time_seconds: float, active_modifier_ids: Array, took_damage: bool) -> Dictionary:
	var res := EndgameContentCatalog.evaluate_mastery(operation_id, clear_time_seconds, target_gold_time_seconds, active_modifier_ids, took_damage)
	return {"rank": int(res.rank), "final_score": res.final_score, "credits": res.credits_awarded,
		"faction_rep": res.faction_reputation_awarded, "unlocked_cosmetic": res.unlocked_cosmetic}


## Sets the parry timing window scale in the accessibility settings.
func set_parry_timing_scale(scale: float) -> void:
	accessibility.parry_timing_window_scale = scale


## The effective parry window with the current accessibility settings.
func calculate_parry_window(base_window_seconds: float) -> float:
	return accessibility.calculate_parry_window(base_window_seconds)


## The effective screen shake with the current accessibility settings.
func calculate_screen_shake(base_intensity: float) -> float:
	return accessibility.calculate_screen_shake(base_intensity)


## The named autoload, or null when running without it.
func _autoload(autoload_name: String) -> Node:
	return get_node_or_null("/root/" + autoload_name)


## Builds the UI and starts the load. Direct scene inspection receives an unsaved preview, never a local save.
func _ready() -> void:
	add_to_group("world_exploration")
	# City exploration score (Wardline soundtrack); the menu or a mission replaces it when it takes over.
	var global := _autoload("Global")
	if global != null:
		global.call("play_score", "exploration")
	InputActionDefaults.initialize()
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	if global != null:
		global.call("set_control_prompt_visible", false)
	_player = ExplorationPlayer.new()
	_player.name = "ExplorationPlayer"
	add_child(_player)
	_encounter = WorldEncounterController.new()
	_encounter.name = "WorldEncounters"
	_encounter.z_index = 3
	add_child(_encounter)
	_encounter.wave_cleared.connect(_on_wave_cleared)
	_player.defeated.connect(_on_player_defeated)
	_build_hud()
	var prompts := _autoload("InputPromptService")
	if prompts != null:
		prompts.call("set_context", "world", ["world_left", "world_right", "world_up", "world_down", "world_map", "world_interact", "world_swap"])
	var sessions := _autoload("SessionManager")
	_session = int(sessions.get("current_session_id")) if sessions != null else -1
	progress = maxi(1, int(global.get("unlocked_levels")) if global != null else 1)
	_run_operation(_load_world)


## Loads only the selected campaign and never treats an outage as missing data. Returns "" or an error text.
func _load_world() -> String:
	var global := _autoload("Global")
	var preferred: String = str(global.get("selected_character")) if global != null else OperativeRoster.STARTER
	var loaded: WorldSave = WorldStorage.load_active(_session, progress, null, preferred) if _session > 0 else null
	state = loaded if loaded != null else WorldSave.after_mission(1)
	var city := CityRegistry.for_identity(state.world)
	_use_city(city if city != null else WorldCatalog.definition())
	_world_time_minutes = state.world_time_minutes
	if _session > 0 and loaded == null and progress == 1:
		return "Finish Mission 1 before entering Neo-Los Angeles."
	var roster := OperativeRoster.begin_level(progress)
	if progress == 5:
		roster = OperativeRoster.begin_level(6)
	roster.set_active(state.operative)
	_player.refresh_operative()
	if global != null:
		global.set("selected_character", roster.active)
	if _session > 0:
		# Keep memory equal to what was written, or the next autosave would restore a stale resume mode.
		var entered := state.copy()
		entered.resume = "world"
		entered.operative = roster.active
		var error := WorldStorage.save_record(_session, entered)
		if not error.is_empty():
			return error
		state = entered
	_place(state.position)
	if state.active_vehicle == WorldContentCatalog.starter_bike().id:
		_player.toggle_bike_at_point(state.position)
	_loaded = true
	_populate_destinations()
	return ""


## Rebases rendering to an integer chunk and discards old layer views before a committed transit or elevator move.
func _place(p: WorldPoint) -> void:
	for view: WorldChunkView in _views.values():
		remove_child(view)
		view.queue_free()
	_views.clear()
	_encounter.clear()
	_origin = p.chunk()
	_player.position = ExplorationPlayer.project(p.x - _origin.x * 128, p.y - _origin.y * 128)
	_rebuild_markers()


## Shifts every resident object by a bounded delta, keeping coordinates precise across the million possible addresses.
func _rebase(center: Vector3i) -> void:
	var shift := ExplorationPlayer.project((_origin.x - center.x) * 128, (_origin.y - center.y) * 128)
	_player.position += shift
	for view: WorldChunkView in _views.values():
		view.position += shift
	for marker in _markers:
		marker.position += shift
	_origin = center


## Pumps worker data, applies at most one chunk per frame, updates alert state and the 48-minute day/night cycle.
func _process(delta: float) -> void:
	if not _loaded:
		return
	var p := position_metres_value()
	var center := p.chunk()
	if center != _origin:
		_rebase(center)
		_rebuild_markers()

	# The clock stops in menus and conversations, as the world's time rules require.
	if not _map_open and not _conversation.is_open():
		_world_time_minutes += delta / 60.0
		if _world_time_minutes >= 48.0:
			_world_time_minutes = fmod(_world_time_minutes, 48.0)
	var is_day := WorldQuestRules.is_day(_world_time_minutes)
	if is_day != _last_is_day:
		_last_is_day = is_day
		_rebuild_markers()

	_stream.pump(center)
	var cache := _stream.cache()
	if not _stream.busy():
		for address: Vector3i in WorldStream.window(center, 2):
			if not cache.has(address):
				_stream.request(center)
				break
	var active := WorldStream.window(center, 1)
	for key: Vector3i in _views.keys():
		if not active.has(key):
			var old_view: WorldChunkView = _views[key]
			remove_child(old_view)
			old_view.queue_free()
			_views.erase(key)
	for key: Vector3i in active:
		if not _views.has(key) and cache.has(key):
			var new_view := WorldChunkView.new()
			new_view.position = ExplorationPlayer.project((key.x - _origin.x) * 128, (key.y - _origin.y) * 128)
			add_child(new_view)
			new_view.initialize(cache[key], definition)
			_views[key] = new_view
			break

	var all_resident := true
	for key: Vector3i in active:
		all_resident = all_resident and _views.has(key)
	_player.movement_enabled = not _busy and not _map_open and not _conversation.is_open() and all_resident
	for view: WorldChunkView in _views.values():
		view.update_roofs(_player.global_position)

	_update_encounters(delta, p)

	# Refresh UI indicators.
	var tod := "Day" if fposmod(_world_time_minutes, 48.0) < 24.0 else "Night"
	_heading.text = "%s  /  %s  [%s]" % [WorldText.get_text(definition.region(p).name), WorldText.get_text(OperativeRoster.current().active), tod]
	# A release can arrive while input is gated (saving, menus, mounting), so guard follows the held state here.
	if _player.is_defending and not Input.is_action_pressed("world_defend"):
		_player.execute_defend(false)

	if _toast_seconds > 0.0:
		_toast_seconds -= delta
	_hint.text = _toast if _toast_seconds > 0.0 else _nearby_hint(p)
	_update_quest_hud()
	var alert_text := ""
	if current_alert != WorldAlert.State.NONE:
		alert_text = " · " + WorldText.get_text(_pascal(WorldAlert.State.keys()[current_alert]))
	_combat_label.text = "%s %d/%d · %s %d/%d%s" % [WorldText.get_text("Health"), roundi(_player.current_health), roundi(_player.max_health),
		WorldText.get_text("Shield"), roundi(_player.current_shield), roundi(_player.max_shield), alert_text]

	# Saving is held during a conversation or pursuit, when a mid-write freeze would interrupt play.
	if not _busy and not _map_open and not _conversation.is_open() and current_alert != WorldAlert.State.PURSUIT:
		_autosave += delta
		if _autosave > 20.0:
			_autosave = 0.0
			if _session > 0:
				_run_operation(func() -> String: return _commit(_build_snapshot()))


## Starts objective waves, advances live drones, and derives the alert from what they are doing.
func _update_encounters(delta: float, p: WorldPoint) -> void:
	# Held while saving: otherwise a just-cleared wave could respawn before its progress is stored.
	# movement_enabled also covers chunk streaming, so drones never advance on a player who cannot move.
	if _player.movement_enabled:
		var combat: WorldQuestRules.QuestAction = null
		if _encounter.wave_key.is_empty():
			combat = WorldQuestRules.find_combat(state, p, progress, OperativeRoster.current().active, _is_recruited)
		# Nearby objectives can overlap. A running wave keeps going until cleared or left, so kills are not reset.
		if combat != null:
			_encounter.start_wave(combat.objective.id, combat.objective.target_location, combat.objective.required_count)
		_encounter.tick(delta, p, _origin, func(damage: float) -> void: _player.take_damage(damage))
	current_alert = _encounter.alert()
	# Fast transit is disabled during active pursuit.
	if _travel != null:
		var selected := _destinations.get_selected_items()
		_travel.disabled = current_alert == WorldAlert.State.PURSUIT or selected.is_empty() or _destination_stations[selected[0]] == null


## Updates the active quest header and objective tracking.
func _update_quest_hud() -> void:
	if _quest_label == null:
		return
	var tracked := WorldQuestRules.tracked(state, _tracked_quest, progress, _is_recruited)
	if tracked != null:
		var required := tracked.quest.required_operative
		var note := ""
		if not required.is_empty() and required != OperativeRoster.current().active:
			note = " (%s)" % WorldText.get_text(required)
		_quest_label.text = "⚡ %s: %s%s" % [WorldText.get_text(tracked.quest.title), WorldText.get_text(tracked.objective.description), note]
		_quest_label.visible = true
	else:
		_quest_label.text = ""
		_quest_label.visible = false


## Whether a required operative has joined the squad in this campaign.
func _is_recruited(operative: String) -> bool:
	return OperativeRoster.current().is_unlocked(operative)


## Copies the live position, operative, clock and vehicle into the state, the one source for every save.
func _build_snapshot() -> WorldSave:
	var snapshot := state.copy()
	snapshot.position = position_metres_value()
	snapshot.operative = OperativeRoster.current().active
	snapshot.world_time_minutes = _world_time_minutes
	snapshot.active_vehicle = WorldContentCatalog.starter_bike().id if _player.is_riding_bike else ""
	return snapshot


## The single decision about what interact does here, shared by the action and its on-screen hint so
## they cannot disagree. Returns {"quest": QuestAction|null, "resident": NamedResident|null, "interior": InteriorDefinition|null}.
func _resolve_interactable(p: WorldPoint) -> Dictionary:
	var is_day := WorldQuestRules.is_day(_world_time_minutes)
	var quest := WorldQuestRules.find_interactable(state, p, progress, is_day, OperativeRoster.current().active, _is_recruited)
	var interior: WorldContentModels.InteriorDefinition = null
	var interior_distance := 14.0
	for i: WorldContentModels.InteriorDefinition in definition.content().interiors:
		var d := i.entrance_location.distance(p)
		if d < interior_distance:
			interior = i
			interior_distance = d
	var resident: WorldContentModels.NamedResident = null
	var resident_distance := 14.0
	for r: WorldContentModels.NamedResident in definition.content().residents:
		var d := (r.day_location if is_day else r.evening_location).distance(p)
		if d < resident_distance:
			resident = r
			resident_distance = d
	return {"quest": quest, "resident": resident, "interior": interior}


## Names the nearest interactable instead of displaying inaccessible quest placeholders.
func _nearby_hint(p: WorldPoint) -> String:
	var found := _resolve_interactable(p)
	var quest: WorldQuestRules.QuestAction = found["quest"]
	var resident: WorldContentModels.NamedResident = found["resident"]
	var interior: WorldContentModels.InteriorDefinition = found["interior"]
	var interact := WorldText.get_text("Interact")
	if quest != null:
		return "%s / %s" % [WorldText.get_text(quest.objective.description), interact]
	var open_entrance := definition.nearby_entrance(p)
	if open_entrance != null and open_entrance.mission <= progress:
		return "%s %d / %s" % [WorldText.get_text("Enter mission"), open_entrance.mission, interact]
	if resident != null:
		return "%s (%s) / %s" % [WorldText.get_text(resident.name), WorldText.get_text(resident.title), interact]
	if interior != null:
		return "%s / %s" % [WorldText.get_text(interior.name), interact]
	# Open entrances returned earlier, so only a locked one can remain here.
	if open_entrance != null:
		return "%s %d" % [WorldText.get_text("Mission locked"), open_entrance.mission]
	var operation := _operation_at(p)
	if operation != null:
		return "%s / %s" % [WorldText.get_text(operation.name), interact]
	if _at_skyport(p):
		return "%s / %s" % [WorldText.get_text("Skyport"), interact]
	var ground := p.with_layer(0)
	for e: WorldPoint in definition.elevators:
		if e.distance(ground) < 8.0:
			return "%s / %s" % [WorldText.get_text("Elevator"), interact]
	if definition.nearest_station(p).position.distance(ground) < 12.0:
		return "%s / %s" % [WorldText.get_text("Free transit"), WorldText.get_text("Open map")]
	for landmark: WorldModels.Landmark in definition.landmarks:
		if landmark.position.distance(p) < 30.0:
			return WorldText.get_text(landmark.name)
	var vehicle_hint := "Dismount bike: V" if _player.is_riding_bike else "Electric bike: V"
	return "%s · %s" % [WorldText.get_text("Walk · Run · Explore"), vehicle_hint]


## Handles map, interaction, vehicle toggle, waypoint and squad actions with a single operation gate.
func _unhandled_input(input: InputEvent) -> void:
	if _conversation.is_open():
		if input.is_action_pressed("ui_cancel"):
			_conversation.cancel()
			get_viewport().set_input_as_handled()
		return
	if input.is_action_pressed("world_map"):
		_toggle_map()
		get_viewport().set_input_as_handled()
		return
	# The controller's attack button doubles as ui_cancel, so combat is read first when no menu is open.
	if not _map_open and not _busy and _loaded and _handle_combat_input(input):
		get_viewport().set_input_as_handled()
		return
	if input.is_action_pressed("ui_cancel"):
		if _map_open:
			_toggle_map()
		get_viewport().set_input_as_handled()
		return
	if _busy or not _loaded:
		return
	if _map_open:
		if input.is_action_pressed("world_zoom_in"):
			_map.change_zoom(1.3)
		if input.is_action_pressed("world_zoom_out"):
			_map.change_zoom(1.0 / 1.3)
		if input.is_action_pressed("world_interact"):
			_map.set_crosshair_waypoint()
		return
	if input.is_action_pressed("world_bike"):
		# Boats stay out of play until waterways work for vehicles, so V only ever means the bike.
		_player.toggle_bike_at_point(position_metres_value())
		get_viewport().set_input_as_handled()
		return
	if input.is_action_pressed("world_swap"):
		OperativeRoster.current().cycle(1)
		_player.refresh_operative()
		var global := _autoload("Global")
		if global != null:
			global.set("selected_character", OperativeRoster.current().active)
	if input.is_action_pressed("world_interact"):
		_interact()


## Launches missions, safehouses, resident dialogues, or elevators.
func _interact() -> void:
	var p := position_metres_value()
	# 1. A current quest step always wins, then an open mission, then a resident, then a building.
	var found := _resolve_interactable(p)
	var quest: WorldQuestRules.QuestAction = found["quest"]
	var resident: WorldContentModels.NamedResident = found["resident"]
	var interior: WorldContentModels.InteriorDefinition = found["interior"]
	if quest != null:
		_open_objective(quest)
		return
	# Residents stand close to some terminals, and must not take over a mission the player is standing at.
	var mission_here := definition.nearby_entrance(p)
	if mission_here != null and mission_here.mission <= progress:
		var mission := mission_here.mission
		_run_operation(func() -> String: return _enter_mission(mission))
		return
	if resident != null:
		# A resident standing at a door must not hide it, so the conversation offers the building too.
		var door := interior
		var extra_label := door.name if door != null else ""
		var extra_action := Callable()
		if door != null:
			extra_action = func() -> void: _enter_safehouse(door)
		_conversation.open(resident.name, [resident.greeting_dialogue], [], func(_choice: Variant) -> void: pass, Callable(), extra_label, extra_action)
		return
	if interior != null:
		_enter_safehouse(interior)
		return
	var operation := _operation_at(p)
	if operation != null:
		_run_operation(func() -> String: return _enter_operation(operation))
		return
	if _at_skyport(p):
		_open_skyport()
		return
	# 4. Check elevators.
	var ground := p.with_layer(0)
	for i in definition.elevators.size():
		if definition.elevators[i].distance(ground) < 8.0 and (p.layer == 0 or p.layer == i + 1):
			var layer := i + 1 if p.layer == 0 else 0
			var target: WorldPoint = definition.elevators[i].with_layer(layer)
			_run_operation(func() -> String: return _move_committed(target))
			return
	# 5. Check transit station.
	if definition.nearest_station(p).position.distance(ground) < 12.0:
		_toggle_map()


## Stows the vehicle. Places offering care restore vitals and become the defeat return point. Other
## buildings give no healing, so an interior inside a hostile pocket is not a free recovery.
func _enter_safehouse(interior: WorldContentModels.InteriorDefinition) -> void:
	if _player.is_riding_bike:
		_player.toggle_bike_at_point(position_metres_value())
	var heals := false
	for service in interior.provided_services:
		heals = heals or service in ["rest_heal", "medical_clinic", "first_aid"]
	if not heals:
		_show_toast(WorldText.get_text(interior.name))
		return
	_player.restore_full_vitals()
	_show_toast("%s · %s" % [WorldText.get_text(interior.name), WorldText.get_text("Vitals restored")])
	var snapshot := _build_snapshot()
	snapshot.last_extraction = interior.entrance_location
	_run_operation(func() -> String: return _commit(snapshot))


## Shows a short message that survives the per-frame hint refresh.
func _show_toast(text: String, seconds: float = 4.0) -> void:
	_toast = text
	_toast_seconds = seconds


## Reads the combat actions. Returns true when the event was used.
func _handle_combat_input(input: InputEvent) -> bool:
	if input.is_action_pressed("world_attack"):
		if _player.execute_attack():
			_encounter.resolve_attack(position_metres_value(), _player.facing, OperativeRegistry.get_profile(OperativeRoster.current().active).melee_primary_damage)
		return true
	if input.is_action_pressed("world_dodge"):
		_player.execute_dodge()
		return true
	if input.is_action_pressed("world_defend"):
		_player.execute_defend(true)
		return true
	if input.is_action_released("world_defend"):
		_player.execute_defend(false)
		return true
	return false


## Shows an objective's conversation. Finishing advances it; leaving changes nothing.
func _open_objective(action: WorldQuestRules.QuestAction) -> void:
	var talk := WorldDialogueCatalog.for_objective(action.objective)
	var choices: Array = []
	if action.objective.type == QuestModels.ObjectiveType.MAKE_CONSEQUENTIAL_CHOICE:
		choices = action.quest.branch_choices
	_conversation.open(talk.speaker, talk.lines, choices, func(choice: Variant) -> void: _advance_objective(action, choice))


## Stores the next step, applying state only after the write succeeds; the final step completes the quest.
func _advance_objective(action: WorldQuestRules.QuestAction, choice: Variant) -> void:
	var quest := action.quest
	_tracked_quest = quest.id
	var next := action.objective_index + 1
	if next >= quest.objectives.size():
		_complete_quest(quest)
		return
	var snapshot := _build_snapshot()
	snapshot.active_quests = state.active_quests.duplicate()
	snapshot.active_quests[quest.id] = next
	if choice != null:
		snapshot.district_choices = state.district_choices.duplicate()
		snapshot.district_choices[quest.region_id] = choice
	_run_operation(func() -> String: return _commit(snapshot))


## A new random GUID-shaped token.
static func _new_guid() -> String:
	var hex := Crypto.new().generate_random_bytes(16).hex_encode()
	return "%s-%s-%s-%s-%s" % [hex.substr(0, 8), hex.substr(8, 4), hex.substr(12, 4), hex.substr(16, 4), hex.substr(20, 12)]


## Commits rewards and completion together. Any receipt other than success is an error, so the retry
## gate offers Retry and the HUD cannot report a save that did not happen.
func _complete_quest(quest: QuestModels.QuestDefinition) -> void:
	var branch: Variant = null
	if quest.branch_choices.size() > 0 and state.district_choices.has(quest.region_id):
		branch = state.district_choices[quest.region_id]
	if not _pending_completions.has(quest.id):
		_pending_completions[quest.id] = _new_guid()
	var token: String = _pending_completions[quest.id]
	_run_operation(func() -> String:
		if _session > 0:
			var receipt := WorldTransactionService.complete_quest(_session, quest.id, branch, token)
			var status := receipt.status
			if status != WorldTransactionService.TransactionStatus.SUCCESS and status != WorldTransactionService.TransactionStatus.ALREADY_COMMITTED:
				return "Quest completion refused: %s" % WorldTransactionService.TransactionStatus.keys()[status]
		_pending_completions.erase(quest.id)
		state = _build_snapshot().with_quest_completed(quest.id, branch)
		_show_toast("%s · +%d %s · +%d %s" % [WorldText.get_text(quest.title), quest.reward.hero_sparks, WorldText.get_text("Sparks"), quest.reward.city_credits, WorldText.get_text("Credits")])
		return "")


## Advances the combat objective whose wave was just cleared.
func _on_wave_cleared(objective_id: String) -> void:
	for quest: QuestModels.QuestDefinition in WorldQuestRules.quests_for(state):
		if not WorldQuestRules.is_available(quest, state, progress, _is_recruited):
			continue
		var action := WorldQuestRules.current(quest, state)
		if action == null or action.objective.id != objective_id:
			continue
		# A personal quest only counts for its own operative; after a mid-fight swap the wave can be retried.
		if not quest.required_operative.is_empty() and quest.required_operative != OperativeRoster.current().active:
			_show_toast(WorldText.get_text(quest.required_operative))
			return
		_advance_objective(action, null)
		return


## Ends the fight and returns to the last safe point. Quests and equipment are kept, and only the
## unfinished wave resets. If the save fails, Retry repeats the same move.
func _on_player_defeated() -> void:
	_encounter.clear()
	_player.restore_full_vitals()
	_show_toast(WorldText.get_text("Defeated. Returned to safe arrival."))
	var safe := state.last_extraction
	_run_operation(func() -> String: return _move_committed(safe))


## Stores mission-resume mode and selected operative before any introduction or scene change.
func _enter_mission(mission: int) -> String:
	var snapshot := _build_snapshot()
	snapshot.resume = "mission"
	snapshot.mission = mission
	var error := _commit(snapshot)
	if not error.is_empty():
		return error
	CampaignProgress.prepare_mission(mission, state.operative)
	LoadingScreen.load_scene(get_tree(), WorldMissionRouting.launch_path(mission))
	return ""


## The city's operation terminal within reach, if any.
func _operation_at(p: WorldPoint) -> WorldContentModels.SideOperationDefinition:
	for o: WorldContentModels.SideOperationDefinition in definition.content().operations:
		if o.terminal_location.distance(p) < 10.0:
			return o
	return null


## Whether the player is standing at this city's Skyport terminal.
func _at_skyport(p: WorldPoint) -> bool:
	return definition.skyport.distance(p) < 10.0


## Saves, then starts a city operation. Finishing it reloads this scene in the same city.
func _enter_operation(operation: WorldContentModels.SideOperationDefinition) -> String:
	var error := _commit(_build_snapshot())
	if not error.is_empty():
		return error
	LoadingScreen.load_scene(get_tree(), operation.scene_path)
	return ""


## Offers every open city as a choice. Flights are free, and blocked during pursuit like transit.
func _open_skyport() -> void:
	if current_alert == WorldAlert.State.PURSUIT:
		_show_toast(WorldText.get_text("Skyport closed during pursuit"))
		return
	var choices: Array = []
	for c: WorldDefinition in CityRegistry.all():
		if c != definition and CityRegistry.is_open(c, _is_recruited, state.mission):
			choices.append(QuestModels.QuestBranchChoice.new(c.id, c.display_name, "Free flight", "", ""))
	if choices.is_empty():
		_show_toast(WorldText.get_text("Skyport"))
		return
	_conversation.open("Skyport", ["Choose a destination."], choices, func(id: Variant) -> void:
		var city := CityRegistry.by_id(str(id))
		if city != null:
			_run_operation(func() -> String: return _travel_to(city)))


## Stores the departure and arrival together, then swaps the loaded city in place. A failed save
## leaves the player where they were. Returns "" or an error text.
func _travel_to(destination: WorldDefinition) -> String:
	var departing := _build_snapshot()
	var arrival: WorldSave
	if _session > 0:
		var result := WorldStorage.travel(_session, departing, destination)
		if not str(result["error"]).is_empty():
			return result["error"]
		arrival = result["arrival"]
	else:
		_preview_records[departing.world] = departing
		var home: WorldSave = _preview_records.get(WorldCatalog.IDENTITY, WorldSave.after_mission(1))
		arrival = WorldStorage.travel_arrival(home, departing, destination, _preview_records.get(destination.identity))
	if _player.is_riding_bike:
		_player.toggle_bike_at_point(position_metres_value())
	state = arrival
	_tracked_quest = ""
	_use_city(destination)
	_place(arrival.position)
	_populate_destinations()
	return ""


## Points every system at a city. A new stream means a batch still running for the old city is discarded.
func _use_city(city: WorldDefinition) -> void:
	_player.city = city
	if city == definition:
		_refresh_city_hud()
		return
	definition = city
	_stream = WorldStream.new(city)
	_map.reset_view()
	_refresh_city_hud()


## Updates the map heading and layer list; a city with no underground hides the layer control.
func _refresh_city_hud() -> void:
	_map_title.text = WorldText.get_text(definition.map_title)
	_layers.clear()
	for text: String in definition.layer_names:
		_layers.add_item(WorldText.get_text(text))
	_layers.visible = definition.layer_names.size() > 1


## Free transit and elevator travel commit first; a failed write leaves position and last committed state unchanged.
func _move_committed(destination: WorldPoint) -> String:
	var snapshot := _build_snapshot()
	snapshot.position = destination
	snapshot.resume = "world"
	var error := _commit(snapshot)
	if not error.is_empty():
		return error
	_place(destination)
	if _map_open:
		_toggle_map()
	return ""


## Commits a snapshot to the account's save slot. Preview mode explicitly has no persistent campaign.
## Returns "" on success or the error text.
func _commit(candidate: WorldSave) -> String:
	if _session > 0:
		var error := WorldStorage.save_record(_session, candidate)
		if not error.is_empty():
			return error
	state = candidate
	return ""


## Runs [param operation] (returns "" or an error text) behind the single operation gate. A failure
## shows Retry, which repeats the same retained operation, and holds navigation and movement until
## storage confirms success.
func _run_operation(operation: Callable) -> void:
	if _busy and _retry_operation.is_valid():
		return
	_busy = true
	_retry_operation = operation
	_retry.visible = false
	_map_retry.visible = false
	_status.text = WorldText.get_text("Saving campaign…")
	_map_status.text = _status.text
	var error: String = operation.call()
	if not is_inside_tree():
		return
	if error.is_empty():
		_retry_operation = Callable()
		_busy = false
		_status.text = WorldText.get_text("Campaign saved" if _session > 0 else "Preview · no active campaign")
		_map_status.text = _status.text
	else:
		_status.text = WorldText.get_text("Save failed. Retry to continue.")
		_map_status.text = _status.text
		_retry.visible = true
		_map_retry.visible = true
		(_map_retry if _map_open else _retry).grab_focus()


## Both HUD and map retries repeat the same retained operation, with no duplicate in-flight writes.
func _retry_pending_operation() -> void:
	var retry := _retry_operation
	_retry_operation = Callable()
	if retry.is_valid():
		_run_operation(retry)


## Stores one validated waypoint. Changing it never teleports or launches missions.
func set_waypoint(p: WorldPoint) -> void:
	if _busy or not definition.in_bounds(p):
		return
	var snapshot := _build_snapshot()
	snapshot.waypoint = p
	_run_operation(func() -> String: return _commit(snapshot))


## Builds nearby landmarks, terminals, residents and safehouses at local coordinates.
func _rebuild_markers() -> void:
	for marker in _markers:
		remove_child(marker)
		marker.queue_free()
	_markers.clear()
	for station: WorldModels.Station in definition.stations:
		_add_marker(station.position, "%s %d" % [WorldText.get_text("Free transit"), station.id + 1], Color("4edee5"), false)
	for landmark: WorldModels.Landmark in definition.landmarks:
		_add_marker(landmark.position, WorldText.get_text(landmark.name), Color("e8bd76"), true)
	for entrance: WorldModels.Entrance in definition.entrances:
		_add_marker(entrance.position, "%s %d" % [WorldText.get_text("Enter mission" if entrance.mission <= progress else "Mission locked"), entrance.mission], Color("ffb26a"), false)
	_add_marker(definition.skyport, WorldText.get_text("Skyport"), Color("9ad0ff"), false)
	for operation: WorldContentModels.SideOperationDefinition in definition.content().operations:
		_add_marker(operation.terminal_location, WorldText.get_text(operation.name), Color("ffb26a"), false)
	for i in definition.elevators.size():
		_add_marker(definition.elevators[i], WorldText.get_text("Elevator"), Color("89d29c"), false)
		_add_marker(definition.elevators[i].with_layer(i + 1), WorldText.get_text("Elevator"), Color("89d29c"), false)
	# Safehouses and interiors.
	for interior: WorldContentModels.InteriorDefinition in definition.content().interiors:
		_add_marker(interior.entrance_location, WorldText.get_text(interior.name), Color("ff80e5"), false)
	# Named residents.
	var is_day := WorldQuestRules.is_day(_world_time_minutes)
	for res: WorldContentModels.NamedResident in definition.content().residents:
		var pos := res.day_location if is_day else res.evening_location
		_add_marker(pos, "%s [%s]" % [WorldText.get_text(res.name), res.title], Color("a0e080"), false)


## Creates a named plaza beacon; distinctive monument silhouettes are selected by destination id.
func _add_marker(p: WorldPoint, text: String, color: Color, monument: bool) -> void:
	var chunk := p.chunk()
	if p.layer != _origin.z or absi(chunk.x - _origin.x) > 1 or absi(chunk.y - _origin.y) > 1:
		return
	var marker := Node2D.new()
	marker.position = ExplorationPlayer.project(p.x - _origin.x * 128, p.y - _origin.y * 128)
	marker.z_index = 2
	add_child(marker)
	_markers.append(marker)
	var diamond := Polygon2D.new()
	diamond.polygon = PackedVector2Array([Vector2(-12, 0), Vector2(0, -7), Vector2(12, 0), Vector2(0, 7)])
	diamond.color = color
	marker.add_child(diamond)
	var plaza := false
	if monument:
		var landmark: WorldModels.Landmark = null
		for l: WorldModels.Landmark in definition.landmarks:
			if l.position.equals(p):
				landmark = l
				break
		if landmark != null:
			plaza = landmark.kind == "plaza"
			var path := "%slandmark_%d.png" % [definition.art_folder, landmark.id]
			if landmark.kind != "plaza" and ResourceLoader.exists(path):
				var sprite := Sprite2D.new()
				sprite.texture = load(path)
				sprite.offset = Vector2(0, -12)
				marker.add_child(sprite)
			if landmark.kind != "plaza":
				var footprint := StaticBody2D.new()
				footprint.collision_layer = 1
				footprint.collision_mask = 2
				footprint.add_child(WorldChunkView._box(ExplorationPlayer.project(12, 8)))
				marker.add_child(footprint)
	var label := Label.new()
	label.text = text
	label.position = Vector2(-160, -100 if plaza else -65)
	label.size = Vector2(320, 40)
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	label.add_theme_font_size_override("font_size", 16)
	label.add_theme_color_override("font_color", color)
	marker.add_child(label)


## Builds responsive map and sidebar controls with native focus navigation and an always reachable retry button.
func _build_hud() -> void:
	_hud = CanvasLayer.new()
	_hud.name = "WorldHUD"
	_hud.layer = 30
	add_child(_hud)
	var root := Control.new()
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_hud.add_child(root)
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)

	var header := VBoxContainer.new()
	header.position = Vector2(24, 20)
	header.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(header)
	_heading = Label.new()
	_heading.add_theme_font_size_override("font_size", 24)
	header.add_child(_heading)
	_quest_label = Label.new()
	_quest_label.modulate = Color("ffea75")
	_quest_label.add_theme_font_size_override("font_size", 16)
	header.add_child(_quest_label)
	_hint = Label.new()
	header.add_child(_hint)
	# Help lines are rich labels so controller prompts show button images (InputGlyphText).
	var movement_help := _help_label()
	movement_help.name = "MovementHelp"
	movement_help.custom_minimum_size = Vector2(600, 0)
	header.add_child(movement_help)

	# On-screen joystick and buttons for phones and tablets; the key/controller help lines hide while
	# they show, because the buttons label themselves.
	touch_controls_node = TouchControls.create(TouchLayout.world())
	add_child(touch_controls_node)
	InputPromptBinding.track(movement_help, func() -> void:
		InputGlyphText.set_label(movement_help, "  |  ".join(PackedStringArray([
			InputPromptBinding.marked("world_left", "Left"), InputPromptBinding.marked("world_right", "Right"),
			InputPromptBinding.marked("world_up", "Up"), InputPromptBinding.marked("world_down", "Down"),
			InputPromptBinding.marked("world_run", "Run"), InputPromptBinding.marked("world_bike", "Bike"),
			InputPromptBinding.marked("world_map", "Map"), InputPromptBinding.marked("world_interact", "Interact"),
			InputPromptBinding.marked("world_swap", "Squad")]))))

	var combat_help := _help_label()
	combat_help.name = "CombatHelp"
	combat_help.custom_minimum_size = Vector2(600, 0)
	header.add_child(combat_help)
	InputPromptBinding.track(combat_help, func() -> void:
		InputGlyphText.set_label(combat_help, "  |  ".join(PackedStringArray([
			InputPromptBinding.marked("world_attack", "Attack"), InputPromptBinding.marked("world_dodge", "Dodge"),
			InputPromptBinding.marked("world_defend", "Guard")]))))
	# Help lines hide while the touch controls show (the buttons label themselves) and while the map is open.
	var show_help := func(touch_shown: bool) -> void:
		movement_help.visible = not touch_shown and not _map_open
		combat_help.visible = not touch_shown and not _map_open
	touch_controls_node.shown_changed.connect(show_help)
	show_help.call(touch_controls_node.is_shown())
	_refresh_world_help = func() -> void: show_help.call(touch_controls_node.is_shown())
	# Squad only cycles the unlocked roster, so it is pointless with one operative.
	touch_controls_node.set_button_visible("world_swap", OperativeRoster.current().unlocked().size() > 1)
	_combat_label = Label.new()
	header.add_child(_combat_label)

	_status = Label.new()
	header.add_child(_status)
	_retry = Button.new()
	_retry.text = WorldText.get_text("Retry Save")
	_retry.visible = false
	header.add_child(_retry)
	_retry.pressed.connect(_retry_pending_operation)

	_mini = WorldMap.new()
	_mini.world = self
	_mini.mini = true
	_mini.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.add_child(_mini)
	_mini.set_anchors_and_offsets_preset(Control.PRESET_TOP_RIGHT)
	_mini.offset_left = -284
	_mini.offset_right = -24
	_mini.offset_top = 24
	_mini.offset_bottom = 204

	_conversation = WorldConversationPanel.new()
	root.add_child(_conversation)

	_map_panel = PanelContainer.new()
	_map_panel.name = "WorldMapPanel"
	_map_panel.visible = false
	var panel_style := StyleBoxFlat.new()
	panel_style.bg_color = Color("0c1826")
	_map_panel.add_theme_stylebox_override("panel", panel_style)
	root.add_child(_map_panel)
	_map_panel.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)

	var margin := MarginContainer.new()
	for side_name in ["margin_left", "margin_right", "margin_top", "margin_bottom"]:
		margin.add_theme_constant_override(side_name, 24)
	_map_panel.add_child(margin)
	var row := HBoxContainer.new()
	margin.add_child(row)
	_map = WorldMap.new()
	_map.name = "WorldMapViewport"
	_map.world = self
	_map.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_map.focus_mode = Control.FOCUS_ALL
	row.add_child(_map)

	var side := VBoxContainer.new()
	side.custom_minimum_size = Vector2(320, 0)
	row.add_child(side)
	_map_title = Label.new()
	_map_title.text = WorldText.get_text(definition.map_title)
	side.add_child(_map_title)
	_map_status = Label.new()
	_map_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	side.add_child(_map_status)
	_map_retry = _add_button(side, "Retry Save", _retry_pending_operation)
	_map_retry.visible = false

	_layers = OptionButton.new()
	for text: String in definition.layer_names:
		_layers.add_item(WorldText.get_text(text))
	_layers.item_selected.connect(func(index: int) -> void: _map.select_layer(index))
	side.add_child(_layers)

	var zoom := HBoxContainer.new()
	side.add_child(zoom)
	_add_button(zoom, "+", func() -> void: _map.change_zoom(1.3))
	_add_button(zoom, "−", func() -> void: _map.change_zoom(1.0 / 1.3))

	var legend := Label.new()
	legend.text = WorldText.get_text("Transit · landmarks · safehouses · mission entrances")
	side.add_child(legend)
	_destinations = ItemList.new()
	_destinations.name = "WorldDestinations"
	_destinations.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_destinations.custom_minimum_size = Vector2(320, 160)
	side.add_child(_destinations)
	_destinations.item_selected.connect(func(index: int) -> void:
		_map.focus_point(_destination_points[index])
		_layers.select(_map.layer)
		_travel.disabled = current_alert == WorldAlert.State.PURSUIT or _destination_stations[index] == null)

	_travel = _add_button(side, "Free transit", func() -> void:
		var selected := _destinations.get_selected_items()
		if selected.size() > 0 and _destination_stations[selected[0]] != null and not _busy and current_alert != WorldAlert.State.PURSUIT:
			var target: WorldPoint = _destination_stations[selected[0]].position
			_run_operation(func() -> String: return _move_committed(target)))

	_add_button(side, "Set waypoint", func() -> void:
		var selected := _destinations.get_selected_items()
		if selected.size() > 0:
			set_waypoint(_destination_points[selected[0]])
		else:
			_map.set_crosshair_waypoint())

	_add_button(side, "Clear waypoint", func() -> void:
		if not _busy:
			var snapshot := _build_snapshot()
			snapshot.waypoint = null
			_run_operation(func() -> String: return _commit(snapshot)))

	_add_button(side, "Return to main menu", func() -> void:
		# After a failed save Retry might never succeed, so the player may leave and lose only the unsaved step.
		if _busy and _retry.visible:
			if is_inside_tree():
				LoadingScreen.load_scene(get_tree(), "res://scenes/main_menu/main_menu.tscn")
			return
		if not _busy:
			_run_operation(func() -> String:
				var error := _commit(_build_snapshot())
				if error.is_empty() and is_inside_tree():
					LoadingScreen.load_scene(get_tree(), "res://scenes/main_menu/main_menu.tscn")
				return error))

	_add_button(side, "Close map", _toggle_map)
	var map_help := _help_label()
	map_help.name = "MapHelp"
	side.add_child(map_help)
	InputPromptBinding.track(map_help, func() -> void:
		var prompts := _autoload("InputPromptService")
		var gamepad: bool = prompts != null and bool(prompts.get("is_gamepad"))
		var lines := "\n".join(PackedStringArray([
			InputPromptBinding.marked("world_left", "Pan left"), InputPromptBinding.marked("world_right", "Pan right"),
			InputPromptBinding.marked("world_zoom_in", "Zoom in"), InputPromptBinding.marked("world_zoom_out", "Zoom out"),
			InputPromptBinding.marked("world_map", "Close map")]))
		if not gamepad:
			lines += "\n" + WorldText.get_text("Right-drag to pan · click for waypoint")
		InputGlyphText.set_label(map_help, lines))


## A wrapping help label that can draw controller button images, at the theme's normal 16 px size.
static func _help_label() -> RichTextLabel:
	return InputGlyphText.create_label(16, Color.WHITE)


## Creates a translated, focusable button whose container controls sizing.
static func _add_button(parent: Container, text: String, action: Callable) -> Button:
	var button := Button.new()
	button.text = WorldText.get_text(text)
	button.pressed.connect(action)
	parent.add_child(button)
	return button


## Lists all destinations immediately; mission progress changes status text rather than hiding geography.
func _populate_destinations() -> void:
	_destinations.clear()
	_destination_points.clear()
	_destination_stations.clear()
	for entrance: WorldModels.Entrance in definition.entrances:
		_destination("%s %d" % [WorldText.get_text("Enter mission" if entrance.mission <= progress else "Mission locked"), entrance.mission], entrance.position, null)
	for landmark: WorldModels.Landmark in definition.landmarks:
		_destination(WorldText.get_text(landmark.name), landmark.position, null)
	_destination(WorldText.get_text("Skyport"), definition.skyport, null)
	for operation: WorldContentModels.SideOperationDefinition in definition.content().operations:
		_destination(WorldText.get_text(operation.name), operation.terminal_location, null)
	# Only safehouses in playable areas are listed.
	for safehouse: WorldContentModels.InteriorDefinition in definition.content().interiors:
		if definition.content().listed_safehouse_ids.has(safehouse.id):
			_destination(WorldText.get_text(safehouse.name), safehouse.entrance_location, null)
	for station: WorldModels.Station in definition.stations:
		_destination("%s / %d" % [WorldText.get_text(definition.region(station.position).name), station.id + 1], station.position, station)
	_destinations.select(0)
	_travel.disabled = true


## Keeps native list indexes associated with stable positions and optional transit endpoints.
func _destination(label: String, p: WorldPoint, station: WorldModels.Station) -> void:
	_destinations.add_item(label)
	_destination_points.append(p)
	_destination_stations.append(station)


## The map blocks movement and starts with keyboard/controller focus on the destination list.
func _toggle_map() -> void:
	_map_open = not _map_open
	_map_panel.visible = _map_open
	_mini.visible = not _map_open
	# The map has its own touch handling (tap for a waypoint) and a Close button.
	if touch_controls_node != null:
		touch_controls_node.set_suppressed(_map_open)
	if _refresh_world_help.is_valid():
		_refresh_world_help.call()
	if _map_open:
		_destinations.grab_focus()


## Restores the menu cursor and prompt policy.
func _exit_tree() -> void:
	Input.mouse_mode = Input.MOUSE_MODE_HIDDEN
	var global := _autoload("Global")
	if global != null:
		global.call("set_control_prompt_visible", true)
