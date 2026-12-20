class_name BaseCharacter
extends CharacterBody2D
## Foundation of every playable character: shared physics, animation state and movement.
## Subclasses override [method _handle_special_actions] to add abilities (attacks, dashes).
## Port of BaseCharacter.cs. The C# version printed a block of debug lines and a 2-second animation
## timer on spawn; those were development aids and are not carried over.

## Horizontal movement speed in pixels per second.
var speed: float = 400.0
## Initial upward velocity of a jump.
var jump_velocity: float = -1000.0
## False once the character has reached the finish line.
var is_moving: bool = true
var sprite2d: AnimatedSprite2D
var jump_sound: AudioStreamPlayer


## Resolves the sprite and sound nodes and starts the idle animation.
func _ready() -> void:
	sprite2d = get_node("Sprite2D")
	jump_sound = get_node("JumpSound")
	if sprite2d != null and sprite2d.sprite_frames != null:
		sprite2d.visible = true
		sprite2d.modulate = Color(1, 1, 1, 1)
		if is_inside_tree():
			sprite2d.play("idle")


## Gravity, movement and animation state each physics frame.
func _physics_process(delta: float) -> void:
	var global := get_node("/root/Global")
	if bool(global.get("reached_finish")):
		sprite2d.animation = "idle"
	# No movement once the character has finished the level.
	if not is_moving:
		sprite2d.animation = "finished"
		return
	# 1. Special actions (a subclass doing an attack or dash) take over this frame.
	if _handle_special_actions():
		# Attacks keep physics; in particular dash velocity must actually move the body.
		if not is_on_floor():
			velocity += get_gravity() * delta
		move_and_slide()
		return
	# 2. Animation state.
	sprite2d.animation = "running" if absf(velocity.x) > 1.0 else "default"
	# 3. Gravity.
	if not is_on_floor():
		velocity += get_gravity() * delta
		sprite2d.animation = "jumping"
	# Non-looping combat animations stop playback; locomotion must explicitly resume it.
	if not sprite2d.is_playing() and is_inside_tree():
		sprite2d.play()
	# 4. Jump.
	if Input.is_action_just_pressed("jump") and is_on_floor():
		velocity.y = jump_velocity
		jump_sound.play()
	var direction := Input.get_axis("left", "right")
	if not is_zero_approx(direction):
		velocity.x = direction * speed
	else:
		# A short, frame-rate-independent stop keeps narrow landing platforms controllable.
		velocity.x = move_toward(velocity.x, 0.0, speed * 8.0 * delta)
	move_and_slide()
	if absf(velocity.x) > 1.0:
		sprite2d.flip_h = velocity.x < 0.0


## Override point: return true when a special action owns this frame (it skips normal movement).
func _handle_special_actions() -> bool:
	return false


## Freezes the character; the finish line calls this.
func stop_movement() -> void:
	is_moving = false
