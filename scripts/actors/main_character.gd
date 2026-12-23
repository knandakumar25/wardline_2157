class_name MainCharacter
extends CharacterBody2D
## The basic playable entity: loads the selected operative's sprite from the Global state and
## supports "sword" and "karate" attacks. Port of MainCharacter.cs.

const SPEED := 400.0
const JUMP_VELOCITY := -1000.0

var _is_moving := true
var _is_attacking := false
var _attack_pressed := false
var _q_pressed := false
var _sprite2d: AnimatedSprite2D
var _jump_sound: AudioStreamPlayer


## Resolves the nodes and loads the selected operative's animations.
func _ready() -> void:
	# Keep the UI from stealing focus on spawn.
	get_viewport().gui_release_focus()
	_sprite2d = get_node("Sprite2D")
	_jump_sound = get_node("JumpSound")
	_load_character_sprites()


## Records attack presses (F / attack action / X, B, right shoulder; Q / Y, left shoulder for karate).
func _input(event: InputEvent) -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		prompts.call("observe_input", event)
	if event is InputEventMouse:
		return
	if event is InputEventKey and (event as InputEventKey).pressed and not (event as InputEventKey).echo:
		var key := event as InputEventKey
		if key.keycode == KEY_F or event.is_action_pressed("attack"):
			_attack_pressed = true
		elif key.keycode == KEY_Q:
			_q_pressed = true
	elif event is InputEventJoypadButton and (event as InputEventJoypadButton).pressed:
		var button := (event as InputEventJoypadButton).button_index
		if button == JOY_BUTTON_X or button == JOY_BUTTON_B or button == JOY_BUTTON_RIGHT_SHOULDER:
			_attack_pressed = true
		elif button == JOY_BUTTON_Y or button == JOY_BUTTON_LEFT_SHOULDER:
			_q_pressed = true


## Loads the selected operative's animation atlas.
func _load_character_sprites() -> void:
	var character := str(get_node("/root/Global").get("selected_character"))
	_sprite2d.sprite_frames = OperativeVisuals.load_frames(character)
	_sprite2d.scale = Vector2(0.16, 0.16)
	_sprite2d.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR
	var material := CanvasItemMaterial.new()
	material.light_mode = CanvasItemMaterial.LIGHT_MODE_UNSHADED
	_sprite2d.material = material
	if is_inside_tree():
		_sprite2d.play("idle")


## Attacks first (grounded or airborne), then movement, jump and gravity.
func _physics_process(delta: float) -> void:
	if bool(get_node("/root/Global").get("reached_finish")):
		_sprite2d.animation = "idle"
	if not _is_moving:
		_sprite2d.animation = "finished"
		return
	if not _is_attacking:
		if _attack_pressed and _sprite2d.sprite_frames.has_animation("sword_attack"):
			_attack_pressed = false
			_start_attack("sword_attack")
			return
		if _q_pressed and _sprite2d.sprite_frames.has_animation("karate_attack"):
			_q_pressed = false
			_start_attack("karate_attack")
			return
	# Reset unused attack flags.
	_attack_pressed = false
	_q_pressed = false
	if _is_attacking:
		return
	_sprite2d.animation = "running" if absf(velocity.x) > 1.0 else "default"
	if not is_on_floor():
		velocity += get_gravity() * delta
		_sprite2d.animation = "jumping"
	var jump_pressed := Input.is_action_just_pressed("jump")
	if not jump_pressed:
		# Fallback for gamepad buttons.
		jump_pressed = Input.is_joy_button_pressed(0, JOY_BUTTON_A) or Input.is_joy_button_pressed(0, JOY_BUTTON_DPAD_UP)
	if jump_pressed and is_on_floor():
		velocity.y = JUMP_VELOCITY
		if _jump_sound != null:
			_jump_sound.play()
	var direction := Input.get_axis("left", "right")
	if is_zero_approx(direction):
		# Analog stick or d-pad when no digital key is held.
		var joy_x := Input.get_joy_axis(0, JOY_AXIS_LEFT_X)
		if absf(joy_x) > 0.25:
			direction = joy_x
		elif Input.is_joy_button_pressed(0, JOY_BUTTON_DPAD_LEFT):
			direction = -1.0
		elif Input.is_joy_button_pressed(0, JOY_BUTTON_DPAD_RIGHT):
			direction = 1.0
	if not is_zero_approx(direction):
		velocity.x = direction * SPEED
	else:
		velocity.x = move_toward(velocity.x, 0.0, 12.0)
	move_and_slide()
	_sprite2d.flip_h = velocity.x < 0.0


## Plays an attack animation and locks movement until it finishes.
func _start_attack(animation_name: String) -> void:
	if is_on_floor():
		velocity.x = 0.0
	_sprite2d.play(animation_name)
	_is_attacking = true
	await _sprite2d.animation_finished
	_is_attacking = false


## Freezes the character; the finish line calls this.
func stop_movement() -> void:
	_is_moving = false
