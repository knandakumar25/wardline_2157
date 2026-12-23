class_name LaterCodeLevel
extends CodeLevel
## Shared base of missions 6 to 12. It adds the sealed section interlocks driven by the mission
## ledger, the ability gates and phase lasers that need physical evidence, the protected-crossing
## trackers, and arena reset helpers for boss fights.

var _required_actions := {}
var _actions := {}
## Protected crossings: array of {"id": String, "tag": String, "crossing": ProtectedCrossing}.
var _crossings: Array = []
var _environment: LaterEnvironmentView


## The mission's progress ledger (every later mission overrides this).
func ledger() -> LaterMissionProgress:
	return null


## Seals the sections: a wall platform on top and one interlock per boundary, opened by the ledger.
func on_level_ready() -> void:
	var bounds := world_bounds()
	add_platform(0, bounds.position.y - 60, bounds.size.x, 60, PalacePlatform.Surface.WALL)
	var ids := ledger().objectives
	var boundaries: Array = []
	if mission_number() == 6:
		boundaries = [[8400.0, "incubation_cleared"], [12900.0, "coolant_override"], [17400.0, "grid_phase"], [22400.0, "siphon_contain"]]
	else:
		boundaries = [[4000.0, ids[0]], [9800.0, ids[3]], [15800.0, ids[6]], [20300.0, ids[8]], [24600.0, ids[11]]]
	for boundary: Array in boundaries:
		var objective: String = boundary[1]
		var interlock := MissionInterlock2D.new()
		interlock.name = "Interlock_" + objective.replace(":", "_")
		interlock.position = Vector2(boundary[0], 600)
		interlock.height = 600 - bounds.position.y
		interlock.accepted = func() -> bool: return ledger().has(objective)
		actors.add_child(interlock)


## The environment artwork family of this mission.
func environment_family() -> String:
	match mission_number():
		6: return "cyber_grave"
		7: return "foundry_forge"
		8: return "stratos_docks"
		9: return "spire_outer_hull"
		10: return "cyber_nexus"
		11: return "apex_bastion"
	return "judgment_day"


## Shows the shared environment artwork instead of a skyline.
func build_backdrop() -> void:
	var layer := CanvasLayer.new()
	layer.name = "BackdropLayer"
	layer.layer = -10
	add_child(layer)
	_environment = LaterEnvironmentView.new()
	_environment.name = "EnvironmentArtwork"
	_environment.family = environment_family()
	_environment.mouse_filter = Control.MOUSE_FILTER_IGNORE
	layer.add_child(_environment)
	_environment.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)


## Scrolls the artwork with the camera.
func update_backdrop() -> void:
	if _environment != null:
		_environment.camera_x = camera.global_position.x


## True when the evidence for [param id] is not required, or has been seen.
func has_action_evidence(id: String) -> bool:
	return not _required_actions.has(id) or _actions.has(id)


## Opens a terminal when the ledger accepts the objective (a Callable taking the id), else says it is locked.
func accept_terminal(terminal: PalaceObjective, objective: String, commit: Callable) -> bool:
	if not commit.call(objective):
		show_dialogue("TERMINAL LOCKED // " + compute_objective(), 2.0)
		return false
	terminal.set_collected()
	return true


## True when the objective's earlier ledger steps are done and the mission is live.
func _action_ready(id: String) -> bool:
	if mission_complete or player == null or player.current_health <= 0 or get_tree().paused:
		return false
	var ids := ledger().objectives
	var index := ids.find(id)
	if index < 0:
		return false
	for i in index:
		if not ledger().has(ids[i]):
			return false
	return true


## Adds a gate that only counts when its ability is used in ledger order.
func add_objective_gate(gate_name: String, kind: AbilityGate.Kind, at: Vector2, objective: String) -> AbilityGate:
	_required_actions[objective] = true
	var solid := kind == AbilityGate.Kind.RUBBLE_WALL or kind == AbilityGate.Kind.SONIC_LOCK
	var gate_size := Vector2(120.0 if solid else 320.0, at.y - world_bounds().position.y)
	var gate := add_gate(gate_name, kind, at, gate_size)
	gate.objective_id = objective
	gate.acceptance = func() -> bool: return _action_ready(objective)
	var target := Label.new()
	target.name = "AbilityTarget"
	target.position = Vector2(-160, -180)
	match kind:
		AbilityGate.Kind.FIRE_VENT: target.text = "OCEANUS // DOUSE"
		AbilityGate.Kind.RUBBLE_WALL: target.text = "TITAN // SLAM"
		AbilityGate.Kind.SONIC_LOCK: target.text = "AURA // RESONATE"
		_: target.text = "SURYA // CROSS WITH BULWARK"
	target.add_theme_color_override("font_color", Color("77efff"))
	gate.add_child(target)
	if kind == AbilityGate.Kind.HEAT_VENT:
		_crossings.append({"id": objective, "tag": LevelCatalog.BULWARK,
			"crossing": ProtectedCrossing.new(at.x - 184.0, at.x + 184.0, world_bounds().position.y + 46.0, at.y - 30.0, 80.0)})
	else:
		gate.gate_cleared.connect(func() -> void:
			_actions[objective] = true
			if kind == AbilityGate.Kind.FIRE_VENT:
				gate.secure_for_evacuation())
	return gate


## Turns a laser into a full-height phase boundary that only a phased player may cross.
func track_phase_boundary(laser: CyberLaserGrid2D, objective: String) -> void:
	_required_actions[objective] = true
	laser.position = Vector2(laser.position.x, world_bounds().position.y)
	laser.beam_length = 600 - world_bounds().position.y
	laser.always_active = true
	laser.damage = 999.0
	_crossings.append({"id": objective, "tag": LevelCatalog.PHASE,
		"crossing": ProtectedCrossing.new(laser.position.x - 30.0, laser.position.x + 30.0, world_bounds().position.y + 46.0, 570.0, 240.0)})
	var label := Label.new()
	label.position = Vector2(laser.position.x - 165.0, 380.0)
	label.text = "MIRAGE // PHASE ACROSS LASER"
	label.add_theme_color_override("font_color", Color("34d399"))
	world.add_child(label)


## Samples every protected crossing and records the evidence when a protected crossing completes.
func update_mission() -> void:
	for crossing: Dictionary in _crossings:
		var protected_now: bool = player.ability_tag == crossing["tag"] and \
			(player.is_phased if crossing["tag"] == LevelCatalog.PHASE else player.is_bulwarked)
		var crossed: bool = crossing["crossing"].sample(player.global_position.x, player.global_position.y, protected_now)
		if crossed and _action_ready(crossing["id"]):
			_actions[crossing["id"]] = true


## Cancels projectiles and Wildfire rounds and resets every crossing tracker.
func clear_transient_combat() -> void:
	for crossing: Dictionary in _crossings:
		crossing["crossing"].reset()
	for child in actors.get_children():
		if child is CampaignProjectile:
			child.cancel()
		elif child is WildfireRound:
			child.process_mode = Node.PROCESS_MODE_DISABLED
			child.queue_free()


## Resets a boss arena for a new attempt unless its third phase is already recorded. Returns true
## when the arena was reset; the caller must then clear its own boss reference and "spawned" flag.
func reset_arena_attempt(boss: Node, prefix: String, formations: Array) -> bool:
	clear_transient_combat()
	if ledger().has(prefix + ":3"):
		return false
	ledger().reset_arena(prefix, formations)
	if is_instance_valid(boss):
		boss.process_mode = Node.PROCESS_MODE_DISABLED
		boss.set_deferred("collision_layer", 0)
		boss.queue_free()
	var hud := get_node_or_null("CyberCombatHud")
	if hud != null:
		hud.hide_campaign_boss()
	return true
