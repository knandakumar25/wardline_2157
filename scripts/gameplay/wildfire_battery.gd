class_name WildfireBattery
extends Node2D
## Stationary siege emplacement with two separately destructible relays and a shielded melee core.

## Mission owning artillery, reinforcement activation and extraction state (ConcreteWildfireMission).
var mission: Node
## Finite reinforcement group triggered once by the first relay.
var reinforcements: WildfireEncounter
## Exposed core, hit by the player's real melee query.
var core: PalaceObjective
## Two independently tracked power relays; completed ones stay destroyed across recovery.
var relays: Array[PalaceObjective] = []
var _status: Label


## Permanent destruction state for the mission instance.
func destroyed() -> bool:
	return mission.progress.has("battery:core")


## The local HUD shows only while the player is in this encounter.
func encounter_active() -> bool:
	return not destroyed() and absf(mission.player.global_position.x - global_position.x) < 1350.0


## Installs the shield and relays before arrival captures the descendant processing state.
func _ready() -> void:
	WildfireVisual.add_sprite(self, "battery", Vector2(400, 230), Vector2(0, -108))
	core = PalaceObjective.new()
	core.name = "Core"
	core.kind = "Beacon"
	core.shield_charges = 2
	add_child(core)
	_add_world_label(core, "WF_BATTERY_CORE", "CORE / DESTROY BOTH POWER RELAYS")
	core.neutralized.connect(_on_core_destroyed)
	relays = [_create_relay("west", -460.0), _create_relay("east", 460.0)]


## Registers an individually identified relay and its one-time shield decrement.
func _create_relay(relay_id: String, x: float) -> PalaceObjective:
	var relay := PalaceObjective.new()
	relay.name = "Relay_" + relay_id
	relay.kind = "Beacon"
	relay.position = Vector2(x, 0)
	relay.neutralized.connect(func() -> void:
		if not mission.progress.complete("relay:" + relay_id):
			return
		core.hit_shield()
		if not core.is_shielded():
			core.get_node("RoleLabel").text = WildfireText.get_text("WF_CORE_EXPOSED", "CORE EXPOSED / ATTACK")
		reinforcements.activate())
	add_child(relay)
	_add_world_label(relay, "WF_BATTERY_RELAY", "POWER RELAY")
	return relay


## Labels roles so the core's shield and otherwise similar machines are readable at combat scale.
static func _add_world_label(target: Node2D, key: String, fallback: String) -> void:
	var label := Label.new()
	label.name = "RoleLabel"
	label.text = WildfireText.get_text(key, fallback)
	label.position = Vector2(-180, -170)
	label.size = Vector2(360, 60)
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	label.modulate = Color("#ffcf8a")
	label.add_theme_font_size_override("font_size", 18)
	target.add_child(label)


## Places a compact local indicator below the lesson prompt, anchored for wide and tall viewports.
func bind_hud(root: Control) -> void:
	_status = Label.new()
	_status.name = "BatteryStatus"
	_status.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_status.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	root.add_child(_status)
	_status.set_anchors_and_offsets_preset(Control.PRESET_CENTER_TOP)
	_status.offset_left = -350.0
	_status.offset_right = 350.0
	_status.offset_top = 175.0
	_status.offset_bottom = 220.0
	_status.add_theme_font_size_override("font_size", 20)
	_status.add_theme_color_override("font_color", Color("#ffcf8a"))


## Recovery can restart an unfinished reinforcement group without spawning a new wave.
func _physics_process(_delta: float) -> void:
	if mission.gameplay_suspended:
		return
	var collected_relays := 0
	for relay in relays:
		if relay.collected:
			collected_relays += 1
	if encounter_active() and collected_relays > 0 and not reinforcements.completed():
		reinforcements.activate()
	if _status == null:
		return
	_status.visible = encounter_active()
	if not _status.visible:
		return
	var phase: String = WildfireText.get_text("WF_BATTERY_SHELLING", "SHELLING — leave the orange markers") \
		if mission.artillery.warning_remaining > 0.0 \
		else WildfireText.get_text("WF_BATTERY_RECOVERY", "RECOVERY — attack the relays / exposed core")
	_status.text = "%s  %d/210  |  %s %d/2\n%s" % [WildfireText.get_text("WF_BATTERY", "SIEGE BATTERY"),
		roundi(core.current_health), WildfireText.get_text("WF_RELAYS", "RELAYS"), collected_relays, phase]


## Destruction ends local artillery permanently; extraction still needs all three civilian groups.
func _on_core_destroyed() -> void:
	if not mission.progress.complete("battery:core"):
		return
	mission.artillery.stop_forever()
	modulate = Color(0.4, 0.45, 0.5)
	mission.show_dialogue(WildfireText.get_text("WF_BATTERY_DOWN", "Battery destroyed. Break the final barrier and secure the last evacuation route."), 7.0)
