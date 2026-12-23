class_name ExplorationPlayer
extends CharacterBody2D
## Eight-direction exploration controller for the open world: on-foot movement, top-down combat
## actions, the starter electric bike and the utility boat. Port of ExplorationPlayer.cs. Mission
## combat controllers are separate and untouched.

## Raised once when health reaches zero. [method restore_full_vitals] re-arms it.
signal defeated

const PIXELS_PER_METRE := 16.0
const GROUND_ANGLE := 0.65
## Length of the dodge's burst of movement and damage immunity.
const DODGE_SECONDS := 0.2
const _DODGE_SPEED := 16.0

## The city being walked in, set by the world scene; decides where water is.
var city: WorldDefinition = WorldCatalog.definition()
var movement_enabled: bool = false
var facing: int = 0
var is_riding_bike: bool = false
var is_riding_boat: bool = false
var in_interior: bool = false

var current_health: float = 100.0
var max_health: float = 100.0
var current_shield: float = 50.0
var max_shield: float = 50.0

var is_attacking: bool = false
var is_defending: bool = false
var attack_cooldown: float = 0.0
var dodge_cooldown: float = 0.0
var shield_regen_timer: float = 0.0

var _dodge_timer: float = 0.0
var _dodge_direction := Vector2.ZERO
var _defeat_raised: bool = false
var _sprite: Sprite2D
var _bike_sprite: Sprite2D
var _bike_engine: AudioStreamPlayer2D
var _boat_sprite: Sprite2D
var _operative: String = ""
var _stride: float = 0.0


## True during the dodge burst; incoming damage is ignored.
func is_dodging() -> bool:
	return _dodge_timer > 0.0


## Creates the small foot collider and angled-camera sprite at a common foot pivot.
func _ready() -> void:
	motion_mode = CharacterBody2D.MOTION_MODE_FLOATING
	collision_layer = 2
	collision_mask = 1
	var shape := CollisionShape2D.new()
	var circle := CircleShape2D.new()
	circle.radius = 5.0
	shape.shape = circle
	add_child(shape)

	_sprite = Sprite2D.new()
	_sprite.hframes = 4
	_sprite.vframes = 8
	_sprite.offset = Vector2(0, -23)
	_sprite.scale = Vector2.ONE * 0.65
	add_child(_sprite)

	# Visual indicator for the electric bike mount.
	_bike_sprite = Sprite2D.new()
	_bike_sprite.name = "BikeMountSprite"
	_bike_sprite.offset = Vector2(0, -10)
	_bike_sprite.scale = Vector2.ONE * 0.7
	_bike_sprite.visible = false
	_bike_sprite.z_index = -1
	add_child(_bike_sprite)
	_bike_sprite.texture = StandInAssets.texture(StandInAssets.BIKE_TEXTURE)
	if _bike_sprite.texture != null:
		# The stand-in is seen from above, so it turns with facing. Move the lift from offset to
		# position so the bike rotates about its own centre rather than swinging around the feet.
		_bike_sprite.offset = Vector2.ZERO
		_bike_sprite.position = Vector2(0, -10)
		_bike_sprite.scale = Vector2.ONE * 0.45
	else:
		# Without the stand-in art, the mount falls back to shapes under the same toggled node.
		_bike_sprite.add_child(_polygon("BikeFrame", "4edee5", [Vector2(-18, -6), Vector2(14, -12), Vector2(20, -6), Vector2(-12, 0)]))
		_bike_sprite.add_child(_polygon("BikeWheelRear", "1b2433", [Vector2(-24, -2), Vector2(-16, -8), Vector2(-8, -2), Vector2(-16, 4)]))
		_bike_sprite.add_child(_polygon("BikeWheelFront", "1b2433", [Vector2(10, -2), Vector2(18, -8), Vector2(26, -2), Vector2(18, 4)]))
	_bike_engine = StandInAssets.add_player(self, StandInAssets.BIKE_ENGINE, -14.0, true)

	# Visual indicator for the utility boat mount.
	_boat_sprite = Sprite2D.new()
	_boat_sprite.name = "BoatMountSprite"
	_boat_sprite.offset = Vector2(0, -5)
	_boat_sprite.scale = Vector2.ONE * 0.8
	_boat_sprite.visible = false
	_boat_sprite.z_index = -1
	add_child(_boat_sprite)

	var camera := Camera2D.new()
	camera.position = Vector2(0, -40)
	camera.position_smoothing_enabled = false
	camera.zoom = Vector2.ONE * 0.8
	add_child(camera)
	refresh_operative()


## A filled polygon node used for the bike's fallback shapes.
static func _polygon(node_name: String, color_hex: String, points: Array) -> Polygon2D:
	var polygon := Polygon2D.new()
	polygon.name = node_name
	polygon.color = Color(color_hex)
	polygon.polygon = PackedVector2Array(points)
	return polygon


## Loads only the selected operative's atlas; all six share one animation contract. Health and
## shield carry over as fractions, so swapping can neither lose nor gain them; the first load is full.
func refresh_operative() -> void:
	var active := OperativeRoster.current().active
	if _operative == active or _sprite == null:
		return
	var health_fraction := 1.0 if _operative.is_empty() or max_health <= 0.0 else current_health / max_health
	var shield_fraction := 1.0 if _operative.is_empty() or max_shield <= 0.0 else current_shield / max_shield
	_operative = active
	var profile := OperativeRegistry.get_profile(active)
	max_health = profile.max_health
	max_shield = profile.max_shield
	current_health = max_health * health_fraction
	current_shield = max_shield * shield_fraction
	var index := maxi(0, ["Cyber Shogun", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade", "Surya Prime"].find(active))
	var path := "res://assets/world/operative_%d.png" % index
	if ResourceLoader.exists(path):
		_sprite.texture = load(path)


## Toggles the electric bike at the origin (used where position does not matter).
func toggle_bike() -> bool:
	return toggle_bike_at_point(WorldPoint.new(0, 0))


## Toggles the electric bike at coordinates.
func toggle_bike_at(x: float, y: float, layer: int = 0) -> bool:
	return toggle_bike_at_point(WorldPoint.new(x, y, layer))


## Toggles mounting the bike on suitable routes: not inside buildings, in water or on a boat.
func toggle_bike_at_point(current_metres: WorldPoint) -> bool:
	if is_riding_bike:
		is_riding_bike = false
		if _bike_sprite != null:
			_bike_sprite.visible = false
		if _bike_engine != null:
			_bike_engine.stop()
		return true
	if in_interior or is_riding_boat or city.water(current_metres):
		return false
	is_riding_bike = true
	is_defending = false
	if _bike_sprite != null:
		_bike_sprite.visible = true
	_update_bike_heading()
	StandInAssets.play(_bike_engine)
	return true


## Points the top-down bike along [member facing]. Facing F moves along (-sin a, cos a) with
## a = F * 45 degrees; the art faces up the image, so it needs a + 180 degrees. The fallback shapes
## are drawn side-on and must not rotate.
func _update_bike_heading() -> void:
	if _bike_sprite != null and _bike_sprite.texture != null:
		_bike_sprite.rotation = facing * PI / 4.0 + PI


## Toggles the utility boat at the origin (used where position does not matter).
func toggle_boat() -> bool:
	return toggle_boat_at_point(WorldPoint.new(0, 0))


## Toggles the utility boat at coordinates.
func toggle_boat_at(x: float, y: float, layer: int = 0) -> bool:
	return toggle_boat_at_point(WorldPoint.new(x, y, layer))


## Toggles mounting the boat: only on water, outside interiors, and not while on the bike.
func toggle_boat_at_point(current_metres: WorldPoint) -> bool:
	if is_riding_boat:
		is_riding_boat = false
		if _boat_sprite != null:
			_boat_sprite.visible = false
		return true
	if in_interior or is_riding_bike or not city.water(current_metres):
		return false
	is_riding_boat = true
	if _boat_sprite != null:
		_boat_sprite.visible = true
	return true


## Top-down light attack for the current operative; false while busy or mounted.
func execute_attack() -> bool:
	if is_attacking or attack_cooldown > 0.0 or is_riding_bike or is_riding_boat:
		return false
	is_attacking = true
	attack_cooldown = 0.45
	shield_regen_timer = 3.0
	return true


## Guard or parry stance; false (and not defending) while mounted.
func execute_defend(active: bool) -> bool:
	if is_riding_bike or is_riding_boat:
		is_defending = false
		return false
	is_defending = active
	return true


## Evasive dash; false on cooldown or while mounted.
func execute_dodge() -> bool:
	if dodge_cooldown > 0.0 or is_riding_bike or is_riding_boat:
		return false
	dodge_cooldown = 1.0
	_dodge_timer = DODGE_SECONDS
	var input := Input.get_vector("world_left", "world_right", "world_up", "world_down") if movement_enabled else Vector2.ZERO
	# With no direction held, dodge along the facing, which uses the same angle convention as _physics_process.
	var angle := facing * PI / 4.0
	_dodge_direction = input.normalized() if input.length_squared() > 0.0 else Vector2(-sin(angle), cos(angle))
	return true


## Applies damage after armour mitigation (halved while defending); shield absorbs first.
func take_damage(raw_damage: float) -> void:
	if is_dodging() or _defeat_raised:
		return
	var profile := OperativeRegistry.get_profile(_operative)
	var mitigated := raw_damage * (1.0 - profile.damage_reduction)
	if is_defending:
		mitigated *= 0.5
	if current_shield > 0.0:
		var absorbed := minf(current_shield, mitigated)
		current_shield -= absorbed
		mitigated -= absorbed
	current_health = maxf(0.0, current_health - mitigated)
	shield_regen_timer = 4.0
	if current_health <= 0.0:
		_defeat_raised = true
		defeated.emit()


## Full health and shield, as in safehouses and clinics; re-arms the defeat signal.
func restore_full_vitals() -> void:
	current_health = max_health
	current_shield = max_shield
	_defeat_raised = false


## Moves at 4 m/s walking, 8 m/s sprinting, 20 m/s on the bike or 14 m/s on the boat.
func _physics_process(delta: float) -> void:
	if not is_inside_tree():
		return
	if attack_cooldown > 0.0:
		attack_cooldown = maxf(0.0, attack_cooldown - delta)
		if attack_cooldown == 0.0:
			is_attacking = false
	if dodge_cooldown > 0.0:
		dodge_cooldown = maxf(0.0, dodge_cooldown - delta)
	# Passive shield regeneration after a delay.
	if shield_regen_timer > 0.0:
		shield_regen_timer -= delta
	elif current_shield < max_shield:
		var profile := OperativeRegistry.get_profile(_operative)
		current_shield = minf(max_shield, current_shield + profile.shield_regen_rate * delta)

	var direction := Input.get_vector("world_left", "world_right", "world_up", "world_down") if movement_enabled else Vector2.ZERO
	var speed: float
	if _dodge_timer > 0.0:
		# The burst replaces normal movement and stops immediately if the world pauses play.
		_dodge_timer = maxf(0.0, _dodge_timer - delta)
		direction = _dodge_direction if movement_enabled else Vector2.ZERO
		speed = _DODGE_SPEED
	elif is_riding_bike:
		speed = 20.0
	elif is_riding_boat:
		speed = 14.0
	else:
		speed = 8.0 if Input.is_action_pressed("world_run") else 4.0

	velocity = Vector2(direction.x, direction.y * GROUND_ANGLE) * (speed * PIXELS_PER_METRE)
	move_and_slide()

	if direction.length_squared() > 0.0:
		# Atlas rows rotate the south-facing rig clockwise.
		facing = (int(roundf(atan2(-direction.x, direction.y) / (PI / 4.0))) + 8) % 8
		_update_bike_heading()
		_stride += delta * (12.0 if speed >= 8.0 else 7.0)
	if _sprite != null:
		_sprite.frame = facing * 4 + (1 + int(_stride) % 3 if direction.length_squared() > 0.0 else 0)


## Projects a small logical offset onto the angled ground plane; never use on absolute world coordinates.
static func project(x: float, y: float) -> Vector2:
	return Vector2(x * PIXELS_PER_METRE, y * PIXELS_PER_METRE * GROUND_ANGLE)
