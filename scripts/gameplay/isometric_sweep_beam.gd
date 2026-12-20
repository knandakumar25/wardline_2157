class_name IsometricSweepBeam
extends Node2D
## Non-lethal visual sweep cue that damages operatives crossing the Terra-Walker's beam.

const SWEEP_SPAN := 285.0

## Horizontal screen-space span of the terraforming beam.
@export var beam_length: float = 880.0
## Vertical travel rate while sweeping the demolition yard.
@export var sweep_speed: float = 150.0
## Set when the beacon is disabled, stopping the effect.
var disabled: bool = false
var _player: CyberShogun
var _elapsed := 0.0
var _damage_cooldown := 0.0


## Finds the shared operative.
func _ready() -> void:
	_player = get_tree().root.find_child("CyberShogun", true, false)


## Moves the beam and damages the player when they touch its visible lane.
func _physics_process(delta: float) -> void:
	if disabled:
		return
	_elapsed += delta
	_damage_cooldown = maxf(0.0, _damage_cooldown - delta)
	position = Vector2(position.x, 400.0 + pingpong(_elapsed * sweep_speed, SWEEP_SPAN) - SWEEP_SPAN * 0.5)
	if is_instance_valid(_player):
		var horizontal := absf(_player.global_position.x - global_position.x)
		var vertical := absf(_player.global_position.y - global_position.y)
		if horizontal < beam_length * 0.5 and vertical < 36.0 and _damage_cooldown <= 0.0:
			_player.take_damage(10.0)
			_damage_cooldown = 1.2
	queue_redraw()


## Renders the violet beam with a soft outline and bright core.
func _draw() -> void:
	if disabled:
		return
	draw_line(Vector2(-beam_length * 0.5, 0), Vector2(beam_length * 0.5, 0), Color(0.67, 0.34, 0.93, 0.32), 16.0, true)
	draw_line(Vector2(-beam_length * 0.5, 0), Vector2(beam_length * 0.5, 0), Color("#d79cff"), 3.0, true)
