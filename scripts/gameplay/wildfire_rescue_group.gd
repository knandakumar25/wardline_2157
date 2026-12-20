class_name WildfireRescueGroup
extends Node2D
## Invulnerable local evacuation vignette: wait behind cover, lock all route fires safe, then walk
## into shelter. Civilians never follow the player or cross a platform gap. The ledger counts
## arrival, not the trigger.

## Stable group id shared by the mission's extraction requirements.
var id: String = ""
## Mission supplying the ledger and localised status messages (a ConcreteWildfireMission).
var mission: Node
## Local enemies and any permanent obstacle that must be cleared first (ledger ids).
var conditions: Array[String] = []
## All these vents must be doused at once before the route is secured.
var route_fires: Array[AbilityGate] = []
## Short same-floor route endpoint, relative to this group's origin.
var shelter_offset: Vector2 = Vector2(440, 0)
## True once local safety is established, including permanent fire suppression.
var route_secured: bool = false
var _family: Node2D
var _instructions: Label
var _travel := 0.0


## True only after the family has arrived; repeated callbacks do not add progress.
func evacuated() -> bool:
	return mission.progress.has("rescue:" + id)


## First unmet local prerequisite, evaluated from current state after recovery.
func status_text() -> String:
	if evacuated():
		return WildfireText.get_text("WF_SHELTER_SAFE", "EVACUATED / SHELTER REACHED")
	if route_secured:
		return WildfireText.get_text("WF_SHELTER_MOVING", "CIVILIANS MOVING / ENTERING SHELTER")
	for cond in conditions:
		if cond.begins_with("encounter:") and not mission.progress.has(cond):
			return WildfireText.get_text("WF_RESCUE_DEFENDERS", "{count} LOCAL DEFENDERS / {group}") \
				.replace("{count}", str(mission.remaining_defenders(cond))).replace("{group}", cond.substr(10))
	for cond in conditions:
		if cond.begins_with("barrier:") and not mission.progress.has(cond):
			return WildfireText.get_text("WF_RESCUE_BARRIER", "ROUTE BLOCKED / APEX TITAN: SLAM / {ability}").replace("{ability}", mission.ability_control())
	for cond in conditions:
		if not mission.progress.has(cond):
			return WildfireText.get_text("WF_RESCUE_BATTERY", "ROUTE UNDER FIRE / DESTROY THE SIEGE BATTERY CORE")
	for fire in route_fires:
		if not fire.cleared:
			return WildfireText.get_text("WF_RESCUE_FIRE", "ROUTE FIRE / OCEANUS: TIDAL TORRENT / {ability}").replace("{ability}", mission.ability_control())
	return WildfireText.get_text("WF_RESCUE_READY", "ROUTE SAFE / PREPARING EVACUATION")


## Creates separate family and shelter art; neither has a combat hurtbox.
func _ready() -> void:
	_family = Node2D.new()
	_family.name = "Family"
	add_child(_family)
	WildfireVisual.add_sprite(_family, "civilians", Vector2(160, 110), Vector2(0, -50))
	var shelter := Node2D.new()
	shelter.name = "Shelter"
	shelter.position = shelter_offset
	add_child(shelter)
	WildfireVisual.add_sprite(shelter, "shelter", Vector2(240, 210), Vector2(0, -95))
	_instructions = Label.new()
	_instructions.name = "RouteInstructions"
	_instructions.position = Vector2(-160, -220)
	_instructions.size = Vector2(420, 100)
	_instructions.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_instructions.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_instructions.modulate = Color("#77efff")
	_instructions.add_theme_font_size_override("font_size", 18)
	add_child(_instructions)


## Checks local prerequisites, then advances a short authored route with no damage or escort AI.
func _physics_process(delta: float) -> void:
	if mission.gameplay_suspended:
		return
	_instructions.text = status_text()
	if evacuated():
		return
	if not route_secured:
		for cond in conditions:
			if not mission.progress.has(cond):
				return
		for fire in route_fires:
			if not fire.cleared:
				return
		for fire in route_fires:
			fire.secure_for_evacuation()
		route_secured = true
		mission.progress.complete("route:" + id)
		queue_redraw()
	_travel = move_toward(_travel, shelter_offset.length(), 80.0 * delta)
	_family.position = shelter_offset.normalized() * _travel if shelter_offset.length_squared() > 0.0 else Vector2.ZERO
	if _travel < shelter_offset.length():
		return
	_family.visible = false
	if mission.progress.complete("rescue:" + id):
		mission.show_dialogue(WildfireText.get_text("WF_GROUP_SAFE", "Civilian group evacuated. Shelter route secured."), 5.0)
	queue_redraw()
	_instructions.text = status_text()


## Cyan route markings contrast with orange fire and shelling zones.
func _draw() -> void:
	draw_line(Vector2(-60, 2), shelter_offset + Vector2(60, 2), Color("#77efff") if route_secured else Color("#77868f"), 4.0)
	draw_circle(shelter_offset + Vector2(0, -160), 11.0, Color("#77ffba") if evacuated() else Color("#ffcf8a"))
