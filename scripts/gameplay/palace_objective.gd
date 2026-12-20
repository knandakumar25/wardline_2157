class_name PalaceObjective
extends Node2D
## Side-view mission props with a destructible beacon and persistent collectible state. [member kind]
## selects the look and behaviour: "Beacon", "Blade", "Memory", "Exit" or "Checkpoint".

## Raised exactly once after beacon integrity reaches zero.
signal neutralized

## Beacon, Blade, Memory, Exit or Checkpoint: determines drawing and damageability.
var kind: String = "Memory"
## Beacon integrity, independent from player and enemy health.
var current_health: float = 210.0
## Collected or destroyed props cannot be interacted with twice.
var collected: bool = false
## Parries still needed to overload the beacon's shield; above zero the beacon ignores all damage.
var shield_charges: int = 0
## Mission-controlled display state for a sealed Blade; pickup rules stay with the mission.
var sealed: bool = false
## True once a Checkpoint shrine has been reached; it then burns bright and stays lit.
var activated: bool = false
var _hurtbox: Area2D
var _time := 0.0


## True while the shield is up.
func is_shielded() -> bool:
	return shield_charges > 0


## Gives a beacon a layer-two area aligned with the player's platform melee hitbox.
func _ready() -> void:
	if kind != "Beacon":
		return
	_hurtbox = Area2D.new()
	_hurtbox.collision_layer = 2
	_hurtbox.collision_mask = 0
	var shape := CollisionShape2D.new()
	shape.position = Vector2(0, -48)
	var rect := RectangleShape2D.new()
	rect.size = Vector2(76, 108)
	shape.shape = rect
	_hurtbox.add_child(shape)
	add_child(_hurtbox)


## Animates emission rings without moving the interaction point.
func _process(delta: float) -> void:
	_time += delta
	queue_redraw()


## Accepts real melee damage only while the demolition beacon is active and unshielded.
func take_damage(damage: float) -> void:
	if kind != "Beacon" or collected or damage <= 0.0 or is_shielded():
		return
	current_health = maxf(0.0, current_health - damage)
	if current_health <= 0.0:
		set_collected()
		if _hurtbox != null:
			_hurtbox.collision_layer = 0
		neutralized.emit()
	queue_redraw()


## Overloads one shield charge (a deflected sentry shot landed near the beacon). True when the
## shield just dropped.
func hit_shield() -> bool:
	if not is_shielded():
		return false
	shield_charges -= 1
	queue_redraw()
	return not is_shielded()


## Marks the prop collected and hides it so retries cannot award duplicate fragments.
func set_collected() -> void:
	collected = true
	visible = false


## Lights a Checkpoint shrine. Other kinds ignore the call.
func activate() -> void:
	if kind != "Checkpoint" or activated:
		return
	activated = true
	queue_redraw()


## Draws grounded machinery, the ceremonial blade, archive glyphs, a checkpoint shrine or the portal.
func _draw() -> void:
	if collected:
		return
	var cyan := Color("#a8eae6")
	var gold := Color("#ebc290")
	if kind == "Checkpoint":
		# A stone lantern shrine: cold until reached, then warm with a halo.
		draw_rect(Rect2(-22, -10, 44, 10), Color("#3b4152"))
		draw_rect(Rect2(-9, -78, 18, 68), Color("#4a5063"))
		draw_rect(Rect2(-26, -104, 52, 28), Color("#2b3040"))
		draw_colored_polygon(PackedVector2Array([Vector2(-38, -104), Vector2(0, -132), Vector2(38, -104)]), Color("#2f3446"))
		draw_rect(Rect2(-14, -98, 28, 18), Color("#ffcf8a") if activated else Color("#4b6a78"))
		if activated:
			var pulse := 1.0 + sin(_time * 3.0) * 0.12
			draw_circle(Vector2(0, -89), 46.0 * pulse, Color(1.0, 0.8, 0.5, 0.14))
			draw_circle(Vector2(0, -89), 26.0 * pulse, Color(1.0, 0.8, 0.5, 0.22))
	elif kind == "Beacon":
		draw_colored_polygon(PackedVector2Array([Vector2(-50, 0), Vector2(-32, -19), Vector2(-25, -100), Vector2(25, -100), Vector2(32, -19), Vector2(50, 0)]), Color("#17222f"))
		draw_rect(Rect2(-24, -96, 48, 80), Color("#394257"))
		draw_rect(Rect2(-11, -91, 22, 67), Color("#b5659c"))
		draw_line(Vector2(0, -88), Vector2(0, -27), Color("#f2adc7"), 5.0, true)
		for i in 3:
			draw_arc(Vector2(0, -62), 23.0 + i * 11.0, PI * 0.1 + _time, PI * 1.8 + _time, 30, Color(0.74, 0.44, 0.88, 0.65), 2.0, true)
		draw_line(Vector2(-42, 5), Vector2(-42.0 + 84.0 * current_health / 210.0, 5), Color("#d58ec0"), 5.0, true)
		if is_shielded():
			# A humming bubble; each remaining charge adds a ring, so players see how many parries are left.
			for c in shield_charges:
				draw_arc(Vector2(0, -56), 74.0 + c * 9.0 + sin(_time * 3.0 + c) * 2.0, 0.0, TAU, 48, Color(0.55, 0.9, 1.0, 0.8 - c * 0.15), 3.0, true)
			draw_circle(Vector2(0, -56), 70.0, Color(0.5, 0.85, 1.0, 0.12))
	elif kind == "Blade":
		draw_rect(Rect2(-48, -18, 96, 18), Color("#1b2d38"))
		draw_line(Vector2(-50, -20), Vector2(50, -20), gold, 4.0, true)
		draw_line(Vector2(-22, -33), Vector2(16, -104), cyan, 7.0, true)
		draw_line(Vector2(-32, -48), Vector2(-2, -34), gold, 5.0, true)
		draw_arc(Vector2(0, -65), 50.0 + sin(_time * 2.0) * 3.0, 0.0, TAU, 36, Color(cyan, 0.35), 2.0, true)
		if sealed:
			draw_rect(Rect2(-60, -125, 120, 125), Color(0.6, 0.35, 0.65, 0.22))
			draw_line(Vector2(-60, -125), Vector2(60, 0), Color("#ffcf8a"), 4.0, true)
			draw_line(Vector2(60, -125), Vector2(-60, 0), Color("#ffcf8a"), 4.0, true)
	elif kind == "Exit":
		draw_rect(Rect2(-58, -174, 12, 174), Color("#8b4d4d"))
		draw_rect(Rect2(46, -174, 12, 174), Color("#8b4d4d"))
		draw_line(Vector2(-78, -176), Vector2(78, -176), gold, 12.0, true)
		draw_arc(Vector2(0, -82), 64.0, 0.0, TAU, 48, Color("#91e9d1"), 3.0, true)
		draw_line(Vector2(-28, -82), Vector2(27, -82), cyan, 3.0, true)
		draw_polyline(PackedVector2Array([Vector2(10, -100), Vector2(28, -82), Vector2(10, -64)]), cyan, 3.0, true)
	else:
		var y := -32.0 + sin(_time * 2.0) * 5.0
		draw_colored_polygon(PackedVector2Array([Vector2(0, y - 23), Vector2(13, y), Vector2(0, y + 23), Vector2(-13, y)]), gold)
		draw_arc(Vector2(0, y), 30.0, 0.0, TAU, 28, Color(gold, 0.4), 1.5, true)
