class_name CyberLaserGrid2D
extends Node2D
## A pulsating laser barrier hazard: periodic on/off timing, neon beam line, local audio hum and
## contact damage to the player.

@export var beam_length: float = 240.0
@export var direction: Vector2 = Vector2.DOWN
@export var active_duration: float = 2.5
@export var inactive_duration: float = 1.5
@export var start_offset: float = 0.0
@export var damage: float = 25.0
@export var laser_color: Color = Color(0.0, 0.94, 1.0, 1.0)
@export var always_active: bool = false

## True while the laser is on.
var is_laser_active: bool = true
var _cycle_timer := 0.0
var _beam_line: Line2D
var _hazard_area: Area2D
var _collision_shape: CollisionShape2D
var _hum_player: AudioStreamPlayer2D
var _glow_light: PointLight2D


## The beam direction, falling back to down when the vector is zero.
func _heading() -> Vector2:
	return direction.normalized() if direction.length_squared() > 0.0 else Vector2.DOWN


## Resolves authored children or builds the beam and damage area for code-instantiated fields.
func _ready() -> void:
	if get_node_or_null("BeamLine") == null:
		var beam := Line2D.new()
		beam.name = "BeamLine"
		beam.default_color = laser_color
		beam.width = 4.0
		beam.add_point(Vector2.ZERO)
		beam.add_point(Vector2.DOWN * beam_length)
		add_child(beam)
	if get_node_or_null("HazardArea") == null:
		var area := Area2D.new()
		area.name = "HazardArea"
		area.collision_layer = 0
		area.collision_mask = 1
		var shape := CollisionShape2D.new()
		shape.name = "CollisionShape2D"
		area.add_child(shape)
		add_child(area)
	_beam_line = get_node_or_null("BeamLine")
	_hazard_area = get_node_or_null("HazardArea")
	_collision_shape = get_node_or_null("HazardArea/CollisionShape2D")
	_hum_player = get_node_or_null("HumPlayer")
	_glow_light = get_node_or_null("GlowLight")
	if _collision_shape != null:
		var segment := SegmentShape2D.new()
		segment.a = Vector2.ZERO
		segment.b = _heading() * beam_length
		_collision_shape.shape = segment
	if _hazard_area != null:
		_hazard_area.body_entered.connect(_on_body_entered)
	_cycle_timer = start_offset
	_update_laser_state(true)


## Cycles on and off and animates the pulse.
func _process(delta: float) -> void:
	if always_active:
		if not is_laser_active:
			_update_laser_state(true)
		_animate_laser_pulse()
		return
	_cycle_timer += delta
	if is_laser_active:
		_animate_laser_pulse()
		if _cycle_timer >= active_duration:
			_cycle_timer = 0.0
			_update_laser_state(false)
	elif _cycle_timer >= inactive_duration:
		_cycle_timer = 0.0
		_update_laser_state(true)


## Buzzing width modulation and glow flicker.
func _animate_laser_pulse() -> void:
	if _beam_line != null:
		_beam_line.width = 3.0 + sin(Time.get_ticks_msec() * 0.03) * 1.2
		_beam_line.set_point_position(0, Vector2.ZERO)
		_beam_line.set_point_position(1, _heading() * beam_length)
	if _glow_light != null:
		_glow_light.energy = 1.4 + sin(Time.get_ticks_msec() * 0.02) * 0.4
		_glow_light.position = _heading() * (beam_length * 0.5)


## Switches the beam, collision, glow and hum.
func _update_laser_state(active: bool) -> void:
	is_laser_active = active
	if _beam_line != null:
		_beam_line.visible = active
	if _collision_shape != null:
		_collision_shape.set_deferred("disabled", not active)
	if _glow_light != null:
		_glow_light.visible = active
	if _hum_player != null and is_inside_tree():
		if active and not _hum_player.playing:
			_hum_player.play()
		elif not active and _hum_player.playing:
			_hum_player.stop()


## Damages a body that touches the live beam.
func _on_body_entered(body: Node2D) -> void:
	if not is_laser_active:
		return
	if body is CyberShogun:
		(body as CyberShogun).take_damage(damage, -_heading() * 250.0 + Vector2(0.0, -120.0))
	elif body.has_method("take_damage") or body.has_method("TakeDamage"):
		CyberShogun._call_either(body, "take_damage", [damage])
