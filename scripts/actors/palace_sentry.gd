class_name PalaceSentry
extends CharacterBody2D
## A SpriteCook vanguard sentry: patrols a bounded hover lane, locks and telegraphs a beam, and
## only damages a player it can see past world collision. Port of PalaceSentry.cs.

## Emitted once, before the sentry is freed, to award mission score.
signal defeated

## Initial integrity; reinforcement drones can set it before entering the tree.
var max_health: float = 70.0
## Remaining integrity.
var current_health: float = 0.0
## Telegraph length before the locked beam fires.
var warning_duration: float = 0.8
## Assigned by the mission so enemies never bind to another scene's player.
var target: CyberShogun

var _origin := Vector2.ZERO
var _aim := Vector2.ZERO
var _time := 0.0
var _cooldown := 1.8
var _windup := 0.0
var _beam := 0.0
var _flash := 0.0
var _contact := 0.0
var _dead := false
var _beam_sound: AudioStreamPlayer2D
var _body: AnimatedSprite2D


## Installs the layer-two hurtbox the platform controller's melee queries hit, plus art and sound.
func _ready() -> void:
	_origin = position
	current_health = max_health
	collision_layer = 2
	collision_mask = 0
	add_to_group("enemies")
	var shape := CollisionShape2D.new()
	var circle := CircleShape2D.new()
	circle.radius = 34.0
	shape.shape = circle
	add_child(shape)
	_beam_sound = StandInAssets.add_player(self, StandInAssets.BEAM_SHOT, -9.0)
	# The 256-pixel cell's body spans roughly y=65..224; centre it on the hovering hurtbox.
	_body = AnimatedSprite2D.new()
	_body.name = "SpriteCookBody"
	_body.sprite_frames = OperativeVisuals.load_frames_at("res://assets/characters/rendered/vanguard.tres")
	_body.animation = "idle"
	_body.scale = Vector2.ONE * 0.42
	_body.offset = Vector2(0, -16)
	_body.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	_body.show_behind_parent = true
	var material := CanvasItemMaterial.new()
	material.light_mode = CanvasItemMaterial.LIGHT_MODE_UNSHADED
	_body.material = material
	add_child(_body)


## Patrols, warns, fires the locked beam and flashes on damage.
func _physics_process(delta: float) -> void:
	if _dead or not is_instance_valid(target):
		return
	_time += delta
	_cooldown -= delta
	_contact -= delta
	_flash = maxf(0.0, _flash - delta)
	_beam = maxf(0.0, _beam - delta)
	if _windup <= 0.0:
		position = _origin + Vector2(sin(_time * 0.65) * 74.0, sin(_time * 2.2) * 12.0)
	var difference := target.global_position - global_position
	if difference.length_squared() < 70.0 * 70.0 and _contact <= 0.0:
		target.take_damage_from(14.0, Vector2(-180 if difference.x < 0.0 else 180, -100), self)
		_contact = 1.1
	if _windup > 0.0:
		_windup -= delta
		if _windup <= 0.0:
			_beam = 0.13
			StandInAssets.play(_beam_sound)
			var query := PhysicsRayQueryParameters2D.create(global_position, global_position + _aim, 1)
			var result := get_world_2d().direct_space_state.intersect_ray(query)
			if not result.is_empty() and result["collider"] is CyberShogun:
				(result["collider"] as CyberShogun).take_damage_from(18.0, Vector2.ZERO, self)
			_cooldown = 2.8
	elif _cooldown <= 0.0 and difference.length_squared() < 500.0 * 500.0 and target.current_health > 0.0:
		# Aim is locked during the warning so players can jump or dash out of the beam.
		_aim = difference.normalized() * 550.0 if difference.length_squared() > 0.001 else Vector2.LEFT * 550.0
		_windup = warning_duration
	if _body != null:
		var frames := _body.sprite_frames.get_frame_count("idle")
		if frames > 0:
			_body.frame = int(_time * _body.sprite_frames.get_animation_speed("idle")) % frames
		_body.flip_h = difference.x < 0.0
		# Values above 1 brighten the sprite, standing in for a hit flash.
		_body.modulate = Color(2.2, 2.2, 2.2) if _flash > 0.0 else Color.WHITE
	queue_redraw()


## Takes melee damage; emits [signal defeated] once at zero.
func take_damage(damage: float) -> void:
	if _dead or damage <= 0.0:
		return
	current_health = maxf(0.0, current_health - damage)
	_flash = 0.15
	if current_health <= 0.0:
		_dead = true
		StandInAssets.play_detached(self, StandInAssets.EXPLOSION, -8.0)
		GameAchievements.enemy_defeated()
		defeated.emit()
		queue_free()
	queue_redraw()


## Draws only the beam telegraph and the damage bar over the sprite.
func _draw() -> void:
	if _windup > 0.0 or _beam > 0.0:
		draw_line(Vector2.ZERO, _aim, Color("#ffad73") if _beam > 0.0 else Color(1, 0.39, 0.36, 0.3), 7.0 if _beam > 0.0 else 1.5, true)
	if current_health < max_health:
		draw_line(Vector2(-30, -44), Vector2(30, -44), Color("#16222d"), 4.0)
		draw_line(Vector2(-30, -44), Vector2(-30 + 60.0 * current_health / max_health, -44), Color("#e889a2"), 4.0)
