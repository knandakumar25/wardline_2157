class_name IsometricMission
extends Node2D
## The optional top-down "Ghost in the Gridlock" operation on the Eternal Zen Dojo map: destroy the
## demolition beacon, recover the Data-Blade, fight the purge drones and extract. Everything (map,
## walls, HUD, pause panel) is built in code. Until the final switch the live autoloads and the
## player scene are still C#, so the autoload calls go through [method CyberShogun._call_either].

const MAP_WIDTH := 4800.0
const MAP_HEIGHT := 1600.0
const LEVEL_TWO_PATH := "res://scenes/gameplay/level2.tscn"
const FONT_PATH := "res://assets/fonts/Orbitron-VariableFont.ttf"

## The player (an isometric operative; untyped until the C# scene is replaced).
var player: Node2D
var beacon_neutralized := false
var data_blade_recovered := false
var mission_complete := false
var memory_fragments_found := 0
var current_objective := "Infiltrate the Eternal Zen Dojo"
## True while the mission is paused.
var is_paused := false
## The on-screen controls node, or null.
var touch_controls_node: Node

var _actors: Node2D
var _map: Sprite2D
var _beacon: IsometricLevelObjective
var _data_blade: IsometricLevelObjective
var _extraction: IsometricLevelObjective
var _sweep_beam: IsometricSweepBeam
var _memory_fragments: Array[IsometricLevelObjective] = []
var _collision_root: Node2D
var _hud: CanvasLayer
var _objective_label: Label
var _dialogue_label: Label
var _purge_label: Label
var _pause_label: Label
var _purge_progress: ProgressBar
var _pause_panel: Control
var _resume_button: Button
var _score: Node
var _checkpoint := Vector2(520, 1160)
var _first_checkpoint_reached := false
var _second_checkpoint_reached := false
var _finishing := false
var _elapsed := 0.0
var _dialogue_remaining := 0.0
## Rich label so controller prompts can show button images.
var _controls_label: RichTextLabel


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	var global_node := get_node_or_null("/root/Global")
	if global_node != null:
		global_node.set("reached_finish", false)
	get_tree().paused = false
	# Optional operations use the "side-operation" cue (replaces the menu music).
	if global_node != null:
		global_node.call("play_score", "side-operation")
		global_node.call("set_control_prompt_visible", false)
	_map = Sprite2D.new()
	_map.name = "IsometricPalaceMap"
	_map.texture = OptionalArt.texture("res://assets/images/level1/ghost_gridlock.png")
	_map.position = Vector2(MAP_WIDTH * 0.5, MAP_HEIGHT * 0.5)
	# Stretches the 4608x1536 file to the 4800x1600 world so the cover collisions land on the drawn props.
	_map.scale = Vector2(MAP_WIDTH / 4608.0, MAP_HEIGHT / 1536.0)
	_map.flip_v = true # the file is stored upside down
	_map.z_index = -100
	_map.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST # keeps the stretched pixel art crisp
	add_child(_map)
	_collision_root = Node2D.new()
	_collision_root.name = "WorldCollision"
	add_child(_collision_root)
	_build_world_bounds()
	_build_cover_collisions()
	_actors = Node2D.new()
	_actors.name = "Actors"
	_actors.y_sort_enabled = true
	add_child(_actors)
	player = (load("res://scenes/gameplay/isometric_operative.tscn") as PackedScene).instantiate()
	player.name = "CyberShogun"
	player.position = Vector2(520, 1160)
	player.set("external_respawn", true)
	player.set("external_respawn", true)
	if player.has_signal("player_defeated"):
		player.connect("player_defeated", _on_player_defeated)
	elif player.has_signal("player_defeated"):
		player.connect("player_defeated", _on_player_defeated)
	_actors.add_child(player)
	_score = _make_score_node()
	add_child(_score)
	var combat_hud: CanvasLayer = (load("res://scenes/gameplay/cyber_combat_hud.tscn") as PackedScene).instantiate()
	combat_hud.name = "CyberCombatHud"
	add_child(combat_hud)
	_spawn_drone_crew()
	_build_objectives()
	_build_user_interface()
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		CyberShogun._call_either(prompts, "set_context", ["isometric", ["iso_move_left", "iso_move_right", "iso_move_up",
			"iso_move_down", "iso_primary_attack", "iso_special_ability", "iso_dash", "iso_interact", "iso_pause"]])
	InputPromptBinding.track(self, _refresh_controls_hint)
	_add_sweep_beam()
	_add_memory_fragments()
	_install_checkpoint_markers()


## The per-level score node: the GDScript LevelScoreManager. Its "points" counter is added to by pickups.
func _make_score_node() -> Node:
	var node := LevelScoreManager.new()
	node.name = "GameManager"
	return node


func _process(delta: float) -> void:
	if is_paused or mission_complete:
		return
	_elapsed += delta
	_dialogue_remaining = maxf(0.0, _dialogue_remaining - delta)
	_dialogue_label.visible = _dialogue_remaining > 0.0
	var purge := clampf(_elapsed / (18.0 * 60.0), 0.0, 1.0)
	_purge_progress.value = purge * 100.0
	_purge_label.text = "CULTURE-ERASURE FIELD  /  STALLED" if beacon_neutralized else "CULTURE-ERASURE FIELD  /  %d%%" % int(round(purge * 100.0))
	_map.modulate = Color.WHITE.lerp(Color("#d8c3df"), purge * 0.19)
	if beacon_neutralized:
		_sweep_beam.disabled = true


func _physics_process(_delta: float) -> void:
	if is_paused or mission_complete or player == null:
		return
	_update_room_objective()
	_update_checkpoints()
	if Input.is_action_just_pressed("iso_interact"):
		interact_with_current_objective()


func _input(event: InputEvent) -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		CyberShogun._call_either(prompts, "observe_input", [event])
	if InputActionDefaults.matches(event, &"iso_pause"):
		_set_paused(not is_paused)
		get_viewport().set_input_as_handled()


## Rebuilds the bottom control hint for the current input style.
func _refresh_controls_hint() -> void:
	if _controls_label == null:
		return
	# The on-screen buttons label themselves, so the key/controller list hides while they show.
	_controls_label.visible = not (touch_controls_node != null and touch_controls_node.call("is_shown"))
	var parts := [InputPromptBinding.marked("iso_move_left", "Left"), InputPromptBinding.marked("iso_move_right", "Right"),
		InputPromptBinding.marked("iso_move_up", "Up"), InputPromptBinding.marked("iso_move_down", "Down"),
		InputPromptBinding.marked("iso_primary_attack", "Attack"), InputPromptBinding.marked("iso_special_ability", "Ability"),
		InputPromptBinding.marked("iso_dash", "Dash"), InputPromptBinding.marked("iso_interact", "Use"),
		InputPromptBinding.marked("iso_pause", "Pause")]
	var text := "  |  ".join(parts)
	var prompts := get_node_or_null("/root/InputPromptService")
	var gamepad := false
	if prompts != null:
		gamepad = bool(prompts.get("is_gamepad")) or bool(prompts.get("is_gamepad"))
	text += "  |  " + tr("Right stick: Aim" if gamepad else "Mouse: Aim")
	InputGlyphText.set_label(_controls_label, text)


func _build_world_bounds() -> void:
	_add_wall(Vector2(0, 800), Vector2(100, MAP_HEIGHT))
	_add_wall(Vector2(MAP_WIDTH, 800), Vector2(100, MAP_HEIGHT))
	_add_wall(Vector2(3600, 0), Vector2(2400, 80))
	_add_wall(Vector2(1800, 800), Vector2(3600, 82))
	_add_wall(Vector2(2400, 400), Vector2(80, 800))
	_add_wall(Vector2(MAP_WIDTH, 400), Vector2(80, 800))
	_add_wall(Vector2(MAP_WIDTH * 0.5, MAP_HEIGHT), Vector2(MAP_WIDTH, 80))


func _build_cover_collisions() -> void:
	for point in [Vector2(1440, 1010), Vector2(1790, 1340), Vector2(2150, 1040), Vector2(1980, 1510), Vector2(2670, 1000),
			Vector2(2940, 1420), Vector2(3370, 1030), Vector2(4110, 1000), Vector2(4480, 1040), Vector2(4710, 1010)]:
		_add_wall(point, Vector2(62, 58), 1.0)


## One static wall rectangle on collision layer 1.
func _add_wall(center: Vector2, size: Vector2, wall_rotation: float = 0.0) -> void:
	var body := StaticBody2D.new()
	body.position = center
	body.rotation = wall_rotation
	body.collision_layer = 1
	body.collision_mask = 0
	var shape := CollisionShape2D.new()
	var rect := RectangleShape2D.new()
	rect.size = size
	shape.shape = rect
	body.add_child(shape)
	_collision_root.add_child(body)


func _spawn_drone_crew() -> void:
	var positions := [Vector2(1510, 1210), Vector2(2080, 1410), Vector2(2680, 1240), Vector2(3260, 1040),
		Vector2(4010, 1300), Vector2(4520, 660)]
	var variants := [Color("#cf668f"), Color("#7967df"), Color("#d08b59"), Color("#52b7b0")]
	for index in positions.size():
		var drone := IsometricPurgeDrone.new()
		drone.name = "PurgeDrone%02d" % (index + 1)
		drone.position = positions[index]
		drone.max_health = 112.0 if index >= 8 else 92.0
		drone.hunt_speed = 92.0 + (index % 3) * 15.0
		drone.drone_color = variants[index % variants.size()]
		drone.defeated.connect(_score.add_point)
		_actors.add_child(drone)


func _build_objectives() -> void:
	_beacon = IsometricLevelObjective.new()
	_beacon.name = "DemolitionBeacon"
	_beacon.kind = "Beacon"
	_beacon.max_health = 360.0
	_beacon.position = Vector2(4200, 350)
	_beacon.neutralized.connect(_on_beacon_neutralized)
	_actors.add_child(_beacon)
	_data_blade = _objective("DataBlade", "DataBlade", Vector2(3020, 365))
	_extraction = _objective("ExtractionGate", "Extraction", Vector2(2540, 540))
	var camera: Camera2D = player.get_node("Camera2D")
	camera.position = Vector2.ZERO
	camera.zoom = Vector2(0.88, 0.88)
	camera.limit_left = 0
	camera.limit_top = 0
	camera.limit_right = int(MAP_WIDTH)
	camera.limit_bottom = int(MAP_HEIGHT)
	camera.position_smoothing_enabled = true
	camera.position_smoothing_speed = 6.0
	camera.enabled = true


## Creates and adds one level objective.
func _objective(objective_name: String, kind: String, at: Vector2) -> IsometricLevelObjective:
	var objective := IsometricLevelObjective.new()
	objective.name = objective_name
	objective.kind = kind
	objective.position = at
	_actors.add_child(objective)
	return objective


func _add_sweep_beam() -> void:
	_sweep_beam = IsometricSweepBeam.new()
	_sweep_beam.name = "TerraformingSweep"
	_sweep_beam.position = Vector2(4200, 420)
	_sweep_beam.z_index = 3
	_actors.add_child(_sweep_beam)


func _add_memory_fragments() -> void:
	for point in [Vector2(1710, 930), Vector2(3170, 1460), Vector2(4560, 1390)]:
		_memory_fragments.append(_objective("MemoryFragment", "Fragment", point))


func _install_checkpoint_markers() -> void:
	_objective("ArchiveCheckpoint", "Checkpoint", Vector2(3720, 1260))
	_objective("DojoCheckpoint", "Checkpoint", Vector2(3480, 700))


func _build_user_interface() -> void:
	_hud = CanvasLayer.new()
	_hud.name = "MissionHUD"
	_hud.layer = 5
	_hud.process_mode = Node.PROCESS_MODE_ALWAYS
	add_child(_hud)
	var root := Control.new()
	root.name = "HUDRoot"
	root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	_hud.add_child(root)
	var objective_panel := _new_panel(Vector2(-410, 18), Vector2(390, 122), Vector2(1, 0))
	root.add_child(objective_panel)
	var vbox := VBoxContainer.new()
	objective_panel.add_child(vbox)
	_objective_label = _new_label("OBJECTIVE  /  INFILTRATE THE ETERNAL ZEN DOJO", 15, Color("#77efff"))
	vbox.add_child(_objective_label)
	_purge_label = _new_label("CULTURE-ERASURE FIELD  /  0%", 12, Color("#ff8bb1"))
	vbox.add_child(_purge_label)
	_purge_progress = ProgressBar.new()
	_purge_progress.custom_minimum_size = Vector2(340, 15)
	_purge_progress.max_value = 100
	_purge_progress.show_percentage = false
	var track := StyleBoxFlat.new()
	track.bg_color = Color("#182333")
	track.border_color = Color("#744170")
	track.set_border_width_all(1)
	var fill := StyleBoxFlat.new()
	fill.bg_color = Color("#e45d91")
	_purge_progress.add_theme_stylebox_override("background", track)
	_purge_progress.add_theme_stylebox_override("fill", fill)
	vbox.add_child(_purge_progress)
	_controls_label = InputGlyphText.create_label(14, Color.WHITE, load(FONT_PATH) as FontFile)
	_controls_label.add_theme_color_override("font_outline_color", Color.BLACK)
	_controls_label.add_theme_constant_override("outline_size", 4)
	_controls_label.set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
	_controls_label.offset_left = 20
	# Keep all binding alternatives above the independent dialogue panel.
	_controls_label.offset_top = -200
	_controls_label.offset_right = -20
	_controls_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_controls_label.offset_bottom = -128
	root.add_child(_controls_label)
	touch_controls_node = TouchControls.create(TouchLayout.isometric())
	add_child(touch_controls_node)
	touch_controls_node.connect("shown_changed", func(_shown: bool) -> void: _refresh_controls_hint())
	_refresh_controls_hint()
	var dialogue_panel := _new_panel(Vector2(-430, -112), Vector2(860, 88), Vector2(0.5, 1))
	root.add_child(dialogue_panel)
	var profile = player.get("active_profile")
	if profile == null:
		profile = player.get("active_profile")
	_dialogue_label = _new_label(_dialogue_for(str(profile.display_name) if profile != null else ""), 14, Color("#ffe9c9"))
	dialogue_panel.add_child(_dialogue_label)
	_dialogue_remaining = 11.0
	_pause_panel = _new_panel(Vector2(-240, -110), Vector2(480, 220), Vector2(0.5, 0.5))
	_pause_panel.visible = false
	root.add_child(_pause_panel)
	_pause_label = _new_label("MISSION PAUSED\n\nPress ESC / START to resume", 22, Color("#77efff"))
	_pause_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_pause_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	# A tappable Resume button: on a phone the on-screen controls hide while paused, so the panel
	# itself must offer a way back.
	var pause_box := VBoxContainer.new()
	pause_box.alignment = BoxContainer.ALIGNMENT_CENTER
	pause_box.add_theme_constant_override("separation", 14)
	_pause_panel.add_child(pause_box)
	pause_box.add_child(_pause_label)
	_resume_button = Button.new()
	_resume_button.name = "ResumeButton"
	_resume_button.text = "Resume"
	_resume_button.custom_minimum_size = Vector2(220, 64)
	_resume_button.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	_resume_button.process_mode = Node.PROCESS_MODE_ALWAYS
	_resume_button.add_theme_font_size_override("font_size", 22)
	_resume_button.pressed.connect(func() -> void: _set_paused(false))
	pause_box.add_child(_resume_button)


## The opening line for the chosen operative.
static func _dialogue_for(operative: String) -> String:
	match operative:
		"Cyber Shogun": return "KAITO: They do not just take our land; they delete our soul. We will save the story."
		"Surya Prime": return "SURYA: Stone can fall and still be rebuilt. The people and their memory survive."
		"Oceanus": return "OCEANUS: This garden remembers every season. The purge will not erase its roots."
		"Mirage Blade": return "MIRAGE: Their scanners see ruins. They will not see the archive beneath them."
		"Apex Titan": return "APEX: Let the walker crush stone. It will not crush the history carried by its people."
		"Aura Phoenicia": return "AURA: Every name and every song endures. I will keep the archive alive."
	return "AXIOM-7: Comm towers report a 98.7% detection probability. Retreat remains advisable."


func _update_room_objective() -> void:
	if beacon_neutralized:
		current_objective = "Extract through the western garden gate" if data_blade_recovered else "Recover the Data-Blade in the dojo core"
	elif player.position.y < 800.0 and player.position.x > 3600.0:
		current_objective = "Destroy the demolition beacon in the Terra-Walker yard"
	elif player.position.y > 800.0 and player.position.x > 3600.0:
		current_objective = "Locate the demolition beacon beyond the archive"
	elif player.position.x > 2400.0:
		current_objective = "Cross the cherry-blossom walk and reach the archive"
	elif player.position.x > 1200.0:
		current_objective = "Fight through the Lantern Court"
	else:
		current_objective = "Infiltrate the Eternal Zen Dojo"
	_objective_label.text = "OBJECTIVE  /  " + current_objective.to_upper()


func _update_checkpoints() -> void:
	if not _first_checkpoint_reached and player.position.x > 3500.0 and player.position.y > 800.0:
		_first_checkpoint_reached = true
		_checkpoint = Vector2(3660, 1190)
		_show_dialogue("AXIOM-7: Archive passage secured. Checkpoint data synchronized.")
	if not _second_checkpoint_reached and player.position.x < 3600.0 and player.position.y < 800.0:
		_second_checkpoint_reached = true
		_checkpoint = Vector2(3470, 660)
		_show_dialogue("The dojo core is ahead. The archive seal is holding.")


## Uses whatever objective is within reach: a fragment, the beacon hint, the Data-Blade or the gate.
func interact_with_current_objective() -> void:
	for fragment in _memory_fragments:
		if fragment.visible and player.global_position.distance_to(fragment.global_position) < 95.0:
			fragment.set_collected()
			memory_fragments_found += 1
			_score.points += 25
			match memory_fragments_found:
				1: _show_dialogue("ARCHIVE LOG: The garden once marked the changing of each imperial season.")
				2: _show_dialogue("ARCHIVE LOG: The dojo sheltered historians during the first occupation.")
				_: _show_dialogue("ARCHIVE LOG: The Data-Blade contains the testimony of every erased district.")
			return
	if not beacon_neutralized and player.global_position.distance_to(_beacon.global_position) < 150.0:
		_show_dialogue("Disable the demolition beacon with aimed attacks before entering the dojo core.")
		return
	if not data_blade_recovered and beacon_neutralized and player.global_position.distance_to(_data_blade.global_position) < 115.0:
		data_blade_recovered = true
		_data_blade.set_collected()
		_update_room_objective()
		_show_dialogue("DATA-BLADE SECURED. AXIOM-7: Enforcer signatures are converging on your position.")
		_spawn_core_reinforcements()
		return
	if data_blade_recovered and player.global_position.distance_to(_extraction.global_position) < 125.0:
		_complete_mission()


func _spawn_core_reinforcements() -> void:
	for point in [Vector2(2780, 460), Vector2(3220, 760), Vector2(3440, 330)]:
		var drone := IsometricPurgeDrone.new()
		drone.name = "ReroutedEnforcer"
		drone.position = point
		drone.max_health = 125.0
		drone.hunt_speed = 125.0
		drone.drone_color = Color("#db546b")
		drone.defeated.connect(_score.add_point)
		_actors.add_child(drone)


## Finishes the operation: unlocks mission 2, saves the score and moves to level 2 after three seconds.
func _complete_mission() -> void:
	if _finishing or not data_blade_recovered:
		return
	_finishing = true
	mission_complete = true
	player.call("stop_movement")
	_extraction.visible = false
	_objective_label.text = "MISSION COMPLETE  /  THE ETERNAL MEMORY"
	_purge_label.text = "DEMOLITION STALLED  /  DATA-BLADE SECURED"
	_dialogue_label.text = "The dojo falls, but the resistance rises. Tokyo remembers."
	_dialogue_label.visible = true
	var global_node := get_node_or_null("/root/Global")
	if global_node != null:
		global_node.call("unlock_next_level", 1)
	_score.save_score("level1")
	await get_tree().create_timer(3.0).timeout
	if is_inside_tree():
		get_tree().change_scene_to_file(LEVEL_TWO_PATH)


func _on_beacon_neutralized() -> void:
	beacon_neutralized = true
	_sweep_beam.disabled = true
	_beacon.visible = false
	_update_room_objective()
	_show_dialogue("AXIOM-7: Beacon neutralized. The demolition field is offline; Enforcer Legion rerouted.")


func _on_player_defeated() -> void:
	_respawn_after_delay()


func _respawn_after_delay() -> void:
	await get_tree().create_timer(0.9).timeout
	if not is_inside_tree() or player == null or not is_instance_valid(player):
		return
	CyberShogun._call_either(player, "reset_at_checkpoint", [_checkpoint])
	CyberShogun._call_either(player, "reset_isometric_transient_state", [])
	_show_dialogue("Checkpoint restored. The purge field continues, but the mission has no time limit.")


func _show_dialogue(text: String) -> void:
	_dialogue_label.text = text
	_dialogue_label.visible = true
	_dialogue_remaining = 8.0


func _set_paused(paused: bool) -> void:
	if mission_complete or is_paused == paused:
		return
	is_paused = paused
	_actors.process_mode = Node.PROCESS_MODE_PAUSABLE if paused else Node.PROCESS_MODE_INHERIT
	_collision_root.process_mode = Node.PROCESS_MODE_PAUSABLE if paused else Node.PROCESS_MODE_INHERIT
	get_tree().paused = paused
	_pause_panel.visible = paused
	if paused and is_inside_tree():
		_resume_button.call_deferred("grab_focus")


## A bordered dark panel anchored at [param anchor] with the given offset and size.
func _new_panel(offset: Vector2, size: Vector2, anchor: Vector2) -> PanelContainer:
	var panel := PanelContainer.new()
	panel.position = offset
	panel.size = size
	panel.anchor_left = anchor.x
	panel.anchor_right = anchor.x
	panel.anchor_top = anchor.y
	panel.anchor_bottom = anchor.y
	panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.015, 0.025, 0.06, 0.88)
	style.border_color = Color(0.1, 0.84, 1, 0.92)
	style.shadow_color = Color(0.1, 0.84, 1, 0.22)
	style.shadow_size = 6
	style.content_margin_left = 14
	style.content_margin_top = 10
	style.content_margin_right = 14
	style.content_margin_bottom = 10
	style.set_border_width_all(2)
	style.set_corner_radius_all(10)
	panel.add_theme_stylebox_override("panel", style)
	return panel


## A wrapped Orbitron label.
func _new_label(text: String, font_size: int, color: Color) -> Label:
	var label := Label.new()
	label.text = text
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	label.add_theme_font_size_override("font_size", font_size)
	label.add_theme_color_override("font_color", color)
	var font := load(FONT_PATH) as FontFile
	if font != null:
		label.add_theme_font_override("font", font)
	return label


func _exit_tree() -> void:
	Input.mouse_mode = Input.MOUSE_MODE_HIDDEN
