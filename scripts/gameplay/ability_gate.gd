class_name AbilityGate
extends Node2D
## An obstacle that only one operative's signature ability can clear. Abilities do not push into
## gates: when the player uses one it announces its tag, position and facing to every node in the
## "ability_gates" group via [method receive_ability], and each gate decides whether that counts.
## Position is the gate's bottom-centre (its feet). Required routes only use gates whose ability is
## already unlocked; others are optional side routes.

## Raised once each time the gate is cleared by its ability.
signal gate_cleared

## The kinds of operative-gated obstacle (laser fields reuse [CyberLaserGrid2D]).
enum Kind {
	FIRE_VENT, ## Burning corridor; Oceanus's douse puts it out for several seconds.
	RUBBLE_WALL, ## Collapsed masonry; Apex Titan's slam breaks it.
	SONIC_LOCK, ## A sealed door; Aura Phoenicia's resonate opens it.
	HEAT_VENT, ## A constant column of heat; only Surya Prime's bulwark crosses it unharmed.
}

## Owning objective id, used by later missions to report accepted physical action evidence.
var objective_id: String = ""
## Optional mission defence/suspension check (a Callable returning bool), run before any state change.
var acceptance: Callable = Callable()
## Which obstacle this is.
var kind: Kind = Kind.RUBBLE_WALL
## Width and height in pixels.
var size: Vector2 = Vector2(320, 170)
## True once the obstacle no longer blocks or harms (rubble broken, lock open, fire out).
var cleared: bool = false
## True after a rescue locks this vent safe; ordinary traversal vents still reignite.
var permanently_safe: bool = false

var _solid: StaticBody2D
var _hurt: Area2D
var _time := 0.0
var _douse_remaining := 0.0
var _hurt_cooldown := 0.0


## The ability tag that clears this gate (see LevelCatalog).
func required_tag() -> String:
	match kind:
		Kind.FIRE_VENT: return LevelCatalog.DOUSE
		Kind.RUBBLE_WALL: return LevelCatalog.SLAM
		Kind.SONIC_LOCK: return LevelCatalog.RESONATE
	return LevelCatalog.BULWARK


## Builds the blocking body (rubble, lock) or the damage area (fire, heat) and joins the gate group.
func _ready() -> void:
	add_to_group("ability_gates")
	if kind == Kind.RUBBLE_WALL or kind == Kind.SONIC_LOCK:
		_solid = StaticBody2D.new()
		_solid.collision_layer = 1
		_solid.collision_mask = 0
		var shape := CollisionShape2D.new()
		var rect := RectangleShape2D.new()
		rect.size = size
		shape.shape = rect
		shape.position = Vector2(0, -size.y * 0.5)
		_solid.add_child(shape)
		add_child(_solid)
	else:
		# Mask 1 sees the player; a slightly inset box keeps grazing a vent's edge from hurting.
		_hurt = Area2D.new()
		_hurt.collision_layer = 0
		_hurt.collision_mask = 1
		var shape2 := CollisionShape2D.new()
		var rect2 := RectangleShape2D.new()
		rect2.size = size * 0.9
		shape2.shape = rect2
		shape2.position = Vector2(0, -size.y * 0.5)
		_hurt.add_child(shape2)
		add_child(_hurt)


## Counts down the douse timer, re-ignites fire afterwards and burns anyone standing in a live vent.
func _physics_process(delta: float) -> void:
	_time += delta
	_hurt_cooldown -= delta
	if kind == Kind.FIRE_VENT and cleared and not permanently_safe:
		_douse_remaining -= delta
		if _douse_remaining <= 0.0:
			cleared = false # the fire catches again; dousing is temporary on purpose
	if _hurt != null and not cleared and _hurt_cooldown <= 0.0:
		for body in _hurt.get_overlapping_bodies():
			if not (body is CyberShogun):
				continue
			var player := body as CyberShogun
			# Sourceless damage counts as environmental, so Phase Blink and Bulwark windows ignore it.
			player.take_damage(45.0 if kind == Kind.HEAT_VENT else 30.0, Vector2(-player.facing_sign * 260.0, -160.0))
			_hurt_cooldown = 0.45
	queue_redraw()


## Locks an already-doused civilian route safe before any civilian starts moving.
func secure_for_evacuation() -> bool:
	if not cleared:
		return false
	permanently_safe = true
	return true


## Offers a used ability to this gate; true when it cleared the gate. Fire needs the douse spray in
## front of the player; rubble and locks need the burst to land within range.
func receive_ability(tag: String, origin: Vector2, facing: float) -> bool:
	if acceptance.is_valid() and acceptance.call() == false:
		return false
	if cleared and kind != Kind.FIRE_VENT:
		return false
	if tag != required_tag():
		return false
	# Distances are measured to the gate's nearest point, not its centre: full-height walls have
	# centres far overhead.
	var rect := Rect2(global_position + Vector2(-size.x * 0.5, -size.y), size)
	var nearest := Vector2(clampf(origin.x, rect.position.x, rect.end.x), clampf(origin.y, rect.position.y, rect.end.y))
	var distance := origin.distance_to(nearest)
	match kind:
		Kind.FIRE_VENT:
			# The torrent is a forward jet: the vent must be ahead of the player and within 320 px.
			var ahead := (nearest.x - origin.x) * facing
			if ahead < -20.0 or distance > 320.0:
				return false
			cleared = true
			_douse_remaining = 8.0
		Kind.RUBBLE_WALL:
			if distance > 280.0:
				return false # a slam shakes the ground around the player
			_break()
		Kind.SONIC_LOCK:
			if distance > 360.0:
				return false # the pulse radiates in every direction
			_break()
		_:
			return false
	gate_cleared.emit()
	return true


## Permanently removes a solid gate's collision and hides it.
func _break() -> void:
	cleared = true
	if _solid != null:
		_solid.get_child(0).set_deferred("disabled", true)
	if is_inside_tree():
		create_tween().tween_property(self, "modulate:a", 0.0, 0.5)
	else:
		visible = false


## Draws flames, a rubble pile, a glowing sonic door or a heat column depending on [member kind].
func _draw() -> void:
	var w := size.x
	var h := size.y
	match kind:
		Kind.RUBBLE_WALL:
			draw_rect(Rect2(-w / 2.0, -h, w, h), Color("#3d3a44"))
			for i in 9:
				var x := -w / 2.0 + (i % 3) * w / 3.0
				var y := -h + (i / 3) * h / 3.0
				draw_rect(Rect2(x + 3.0, y + 3.0, w / 3.0 - 6.0, h / 3.0 - 6.0), Color("#5a5663") if i % 2 == 0 else Color("#4a4652"))
			draw_line(Vector2(-w / 2.0, -h), Vector2(w / 2.0, -h + 14.0), Color("#262330"), 5.0)
		Kind.SONIC_LOCK:
			draw_rect(Rect2(-w / 2.0, -h, w, h), Color("#1f2b3b"))
			draw_rect(Rect2(-w / 2.0, -h, 8.0, h), Color(Color("#77efff"), 0.5))
			draw_rect(Rect2(w / 2.0 - 8.0, -h, 8.0, h), Color(Color("#77efff"), 0.5))
			for r in 3:
				draw_arc(Vector2(0, -h / 2.0), 18.0 + r * 12.0 + sin(_time * 3.0 + r) * 3.0, 0.0, TAU, 28, Color(Color("#8ab7ff"), 0.8 - r * 0.2), 3.0)
		_:
			draw_rect(Rect2(-w / 2.0, -10.0, w, 10.0), Color("#26303b"))
			if cleared:
				draw_circle(Vector2(0, -14), 10.0 + sin(_time * 8.0) * 2.0, Color(Color("#7ec8ff"), 0.6)) # puddle / steam
				return
			var hot := Color("#ffcf6a") if kind == Kind.HEAT_VENT else Color("#ff6a2e")
			for i in 7:
				var x2 := -w / 2.0 + (i + 0.5) * w / 7.0
				var flame := h * (0.55 + 0.4 * absf(sin(_time * 5.0 + i * 1.7)))
				draw_colored_polygon(PackedVector2Array([Vector2(x2 - w / 16.0, -10), Vector2(x2, -10.0 - flame), Vector2(x2 + w / 16.0, -10)]), Color(hot, 0.85))
