class_name WildfireGunner
extends CharacterBody2D
## Stationary low-profile gunner: lock aim, fire three parryable cyan rounds, then visibly recover.

## Single death notification for the finite encounter.
signal defeated

## Player supplied by the owning encounter, never discovered across scene boundaries.
var target: CyberShogun
## The combat host (mission) that owns transient bullets and recovery cancellation.
var mission: Node
## Sentry-equivalent integrity; difficulty comes from composition, not health inflation.
var health: float = 70.0
## Readable state for diagnostics: aim, burst or recovery.
var state: String = "recovery"
## Time the locked aim stays visible before the three-shot burst.
var warning_duration: float = 1.1
## Rest time after a burst before it can aim again.
var recovery_duration: float = 2.1
var _clock := 1.2
var _shots := 0
var _aim := Vector2.LEFT
var _round_sound: AudioStreamPlayer2D


## Builds a layer-two melee hurtbox and installs the matching generated sprite when available.
func _ready() -> void:
	collision_layer = 2
	collision_mask = 0
	add_to_group("enemies")
	var shape := CollisionShape2D.new()
	shape.position = Vector2(0, -36)
	var rect := RectangleShape2D.new()
	rect.size = Vector2(64, 72)
	shape.shape = rect
	add_child(shape)
	WildfireVisual.add_sprite(self, "gunner", Vector2(110, 100), Vector2(0, -44))
	_round_sound = StandInAssets.add_player(self, StandInAssets.ROUND_SHOT, -11.0)


## Locks a clear firing line for the configured warning; bullets never home after the warning.
func _physics_process(delta: float) -> void:
	if health <= 0.0 or mission.gameplay_suspended or not is_instance_valid(target):
		return
	_clock -= delta
	var muzzle := global_position + Vector2(0, -45)
	var difference := target.global_position - muzzle
	if _clock <= 0.0:
		if state == "aim":
			state = "burst"
			_shots = 0
		if state == "burst":
			mission.launch_round(muzzle, _aim, self)
			StandInAssets.play(_round_sound)
			_shots += 1
			_clock = 0.22
			if _shots == 3:
				state = "recovery"
				_clock = recovery_duration
		elif difference.length_squared() < 650.0 * 650.0 and target.current_health > 0.0:
			var hit := get_world_2d().direct_space_state.intersect_ray(PhysicsRayQueryParameters2D.create(muzzle, target.global_position, 1))
			if not hit.is_empty() and hit["collider"] == target:
				_aim = difference.normalized() if difference.length_squared() > 0.001 else Vector2.LEFT
				state = "aim"
				_clock = warning_duration
	queue_redraw()


## Takes the player's melee damage (and the existing ranged parry reflection).
func take_damage(damage: float) -> void:
	if health <= 0.0 or damage <= 0.0:
		return
	health = maxf(0.0, health - damage)
	if health > 0.0:
		return
	StandInAssets.play_detached(self, StandInAssets.EXPLOSION, -8.0)
	defeated.emit()
	queue_free()


## State markers stay legible over the sprite: thin cyan aim, bright muzzle, grey recovery.
func _draw() -> void:
	draw_rect(Rect2(-32, -12, 64, 12), Color("#263748"))
	draw_circle(Vector2(0, -47), 7.0, Color("#83929e") if state == "recovery" else Color("#77efff"))
	if state == "aim":
		draw_line(Vector2(0, -45), Vector2(0, -45) + _aim * 620.0, Color(0.3, 0.9, 1.0, 0.55), 2.0)
