class_name CoolantVent
extends Area2D
## Cryogenic or superheated coolant vent hazard for subterranean levels: periodically vents a
## damaging steam column. Oceanus's Douse or a terminal override can neutralise it.

## Height of the steam jet in pixels.
@export var vent_height: float = 220.0
## Width of the jet in pixels.
@export var vent_width: float = 48.0
## Venting duration in seconds.
@export var active_duration: float = 2.0
## Downtime in seconds.
@export var inactive_duration: float = 2.0
## Start offset in seconds, to stagger vents.
@export var start_offset: float = 0.0
## Damage per hit.
@export var damage: float = 20.0
## Vapour tint (cryogenic cyan by default).
@export var vapor_color: Color = Color(0.2, 0.85, 1.0, 0.85)

## True while expelling steam.
var is_venting: bool = true
## True once neutralised by an ability or objective.
var is_neutralized: bool = false
var _timer := 0.0
var _collision: CollisionShape2D


## Builds the damage column.
func _ready() -> void:
	_timer = start_offset
	collision_layer = 0
	collision_mask = 2 # matches the player layer
	monitoring = true
	var rect := RectangleShape2D.new()
	rect.size = Vector2(vent_width, vent_height)
	_collision = CollisionShape2D.new()
	_collision.shape = rect
	_collision.position = Vector2(0, -vent_height / 2.0)
	add_child(_collision)
	body_entered.connect(_on_body_entered)


## Cycles venting states and updates the steam opacity.
func _process(delta: float) -> void:
	if is_neutralized:
		if is_venting:
			is_venting = false
			_collision.set_deferred("disabled", true)
			queue_redraw()
		return
	_timer += delta
	var should_vent := fposmod(_timer, active_duration + inactive_duration) < active_duration
	if should_vent != is_venting:
		is_venting = should_vent
		_collision.set_deferred("disabled", not is_venting)
	queue_redraw()


## Neutralises the vent permanently (Oceanus douse or a puzzle override).
func neutralize() -> void:
	is_neutralized = true
	is_venting = false
	if _collision != null:
		_collision.set_deferred("disabled", true)
	queue_redraw()


## Damages a body in the live column.
func _on_body_entered(body: Node2D) -> void:
	if not is_venting or is_neutralized:
		return
	if body is CyberShogun:
		(body as CyberShogun).take_damage(damage)
	elif body.has_method("take_damage") or body.has_method("TakeDamage"):
		CyberShogun._call_either(body, "take_damage", [damage])


## Draws the grille and the pulsing steam jet.
func _draw() -> void:
	draw_rect(Rect2(-vent_width / 2.0 - 4.0, -10.0, vent_width + 8.0, 10.0), Color("14222e"))
	draw_line(Vector2(-vent_width / 2.0, 0), Vector2(vent_width / 2.0, 0), vapor_color, 3.0)
	if not is_venting or is_neutralized:
		return
	var pulse := 0.6 + 0.4 * sin(_timer * 12.0)
	draw_rect(Rect2(-vent_width / 2.0, -vent_height, vent_width, vent_height), Color(vapor_color.r, vapor_color.g, vapor_color.b, 0.45 * pulse))
	draw_rect(Rect2(-vent_width / 4.0, -vent_height * 0.9, vent_width / 2.0, vent_height * 0.9), Color(1, 1, 1, 0.6 * pulse))
