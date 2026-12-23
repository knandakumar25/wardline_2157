class_name WorldHostile
extends Node2D
## One SpriteCook vanguard for open-world encounters. Position and logic use world metres; the node
## is only a drawing, and movement does not collide with terrain. Attacks wind up visibly before
## landing, so a dodge or stepping away avoids them. Port of WorldHostile.cs.

## Awareness, which drives the local alert state.
enum Awareness { UNAWARE, INVESTIGATING, ENGAGED }

const MAX_HEALTH := 60.0
const MOVE_SPEED := 5.0
const ATTACK_RANGE := 3.2
const ATTACK_DAMAGE := 12.0
const WINDUP_SECONDS := 0.7
const RECOVERY_SECONDS := 1.6
const _ENGAGE_RANGE := 12.0
const _INVESTIGATE_RANGE := 25.0

## World position in metres.
var x_metres: float = 0.0
var y_metres: float = 0.0
var health: float = MAX_HEALTH
var state: Awareness = Awareness.UNAWARE

var _windup: float = 0.0
var _recovery: float = 0.0
var _strike_sound: AudioStreamPlayer2D
var _body: AnimatedSprite2D
var _animation_time: float = 0.0


## Adds the canonical SpriteCook body and the optional strike sound.
func _ready() -> void:
	_strike_sound = StandInAssets.add_player(self, StandInAssets.STRIKE, -9.0)
	# SpriteCook's 256-pixel cell has its feet at y=224: offset -96 aligns them with this actor's
	# ground ring. Keep the existing world position and attack origin intact.
	_body = AnimatedSprite2D.new()
	_body.name = "SpriteCookBody"
	_body.sprite_frames = OperativeVisuals.load_frames_at("res://assets/characters/rendered/vanguard.tres")
	_body.animation = "idle"
	_body.scale = Vector2.ONE * 0.28
	_body.offset = Vector2(0, -96)
	_body.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	_body.show_behind_parent = true
	var material := CanvasItemMaterial.new()
	material.light_mode = CanvasItemMaterial.LIGHT_MODE_UNSHADED
	_body.material = material
	add_child(_body)


## The public eight-direction numbering callers use: south=8, west=2, north=4, east=6.
func robot_direction(dx: float, dy: float) -> int:
	var facing := (int(roundf(atan2(-dx, dy) / (PI / 4.0))) + 8) % 8
	return 8 if facing == 0 else facing


## Advances the idle cycle and faces the target; no invented attack or walk sheets.
func _update_body(delta: float, dx: float) -> void:
	if _body == null:
		return
	_animation_time += delta
	var frames := _body.sprite_frames.get_frame_count("idle")
	if frames > 0:
		_body.frame = int(_animation_time * _body.sprite_frames.get_animation_speed("idle")) % frames
	_body.flip_h = dx < 0.0


## Sets the starting position before the drone joins the tree.
func spawn(x: float, y: float) -> void:
	x_metres = x
	y_metres = y


## Applies player damage and alerts the drone. Returns true when this hit destroys it.
func hit(damage: float) -> bool:
	if health <= 0.0:
		return false
	health -= damage
	state = Awareness.ENGAGED
	if is_inside_tree():
		queue_redraw()
	if health <= 0.0:
		StandInAssets.play_detached(self, StandInAssets.EXPLOSION, -8.0)
	return health <= 0.0


## Advances perception, movement and the attack timer, then updates the drawn position. Engaged
## drones stay engaged. A landing attack calls [param strike] with the damage.
func tick(delta: float, player: WorldPoint, origin: Vector3i, strike: Callable) -> void:
	var dx := player.x - x_metres
	var dy := player.y - y_metres
	var distance := sqrt(dx * dx + dy * dy)
	if distance < _ENGAGE_RANGE:
		state = Awareness.ENGAGED
	elif state != Awareness.ENGAGED:
		state = Awareness.INVESTIGATING if distance < _INVESTIGATE_RANGE else Awareness.UNAWARE
	if _recovery > 0.0:
		_recovery = maxf(0.0, _recovery - delta)
	if state == Awareness.ENGAGED:
		if _windup > 0.0:
			_windup -= delta
			if _windup <= 0.0:
				_windup = 0.0
				_recovery = RECOVERY_SECONDS
				# The attack resolves on current distance, so moving away during the windup avoids it.
				if distance <= ATTACK_RANGE:
					strike.call(ATTACK_DAMAGE)
					StandInAssets.play(_strike_sound)
				queue_redraw()
		elif distance <= ATTACK_RANGE - 0.4:
			if _recovery <= 0.0:
				_windup = WINDUP_SECONDS
				queue_redraw()
		elif distance > 0.001:
			var step := minf(MOVE_SPEED * delta, distance)
			x_metres += dx / distance * step
			y_metres += dy / distance * step
	_update_body(delta, dx)
	position = ExplorationPlayer.project(x_metres - origin.x * 128, y_metres - origin.y * 128)


## Draws only the ground ring, windup range and health bar; absent art leaves no fallback body.
func _draw() -> void:
	draw_arc(Vector2.ZERO, 9.0, 0.0, TAU, 16, Color(0, 0, 0, 0.5), 2.0)
	if _windup > 0.0:
		# Range is in metres, so the ring is squashed like the ground to show the real safe distance.
		draw_set_transform(Vector2.ZERO, 0.0, Vector2(1, ExplorationPlayer.GROUND_ANGLE))
		draw_arc(Vector2.ZERO, ATTACK_RANGE * ExplorationPlayer.PIXELS_PER_METRE, 0.0, TAU, 32, Color("ff3b30"), 2.0)
		draw_set_transform(Vector2.ZERO, 0.0, Vector2.ONE)
	draw_rect(Rect2(-14, -44, 28.0 * maxf(0.0, health) / MAX_HEALTH, 3), Color("ff6b5e"))
