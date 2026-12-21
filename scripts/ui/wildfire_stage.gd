class_name WildfireStage
extends Control
## Six analytically sampled arrival shots using separate planar layers: district, arrival, mortar
## deployment, comms map, descent and evacuation road. Port of WildfireStage.cs. Everything drawn is
## a pure function of [member seconds], so seeking never accumulates particles or timers.

## Timeline position in seconds.
var seconds := 0.0
## Configurable resource root for fallback verification.
var art_path := "res://assets/cutscenes/wildfire/"

var _city: Texture2D
var _city_lights: Texture2D
var _checkpoint: Texture2D
var _lights: Texture2D
var _poses: Texture2D
var _civilians: Texture2D
var _siege: Texture2D
var _blade: Texture2D
var _civilian_lights: Texture2D
var _siege_lights: Texture2D
const CYAN := Color("77e5eb")


## True when the essential composition layers exist; optional light layers may be absent.
func resources_available() -> bool:
	return _checkpoint != null and _poses != null and _civilians != null and _siege != null and _blade != null


## Loads the existing skyline and the arrival family once, checking paths before resource loading.
func _ready() -> void:
	_city = _load_texture("res://assets/cutscenes/deployment/live/city_base.png")
	_city_lights = _load_texture("res://assets/cutscenes/deployment/live/city_lights.png")
	_checkpoint = _load_texture(art_path + "checkpoint_structure.png")
	_lights = _load_texture(art_path + "checkpoint_lights.png")
	_poses = _load_texture(art_path + "poses.png")
	_civilians = _load_texture(art_path + "civilians_structure.png")
	_blade = _load_texture(art_path + "blade.png")
	_civilian_lights = _load_texture(art_path + "civilians_lights.png")
	_siege_lights = _load_texture(art_path + "siege_lights.png")
	_siege = _load_texture(art_path + "siege_structure.png")


## A missing resource participates in safe fallback without logging a loader error.
static func _load_texture(path: String) -> Texture2D:
	return load(path) as Texture2D if ResourceLoader.exists(path) else null


## Draws one frame of the arrival sequence at the current [member seconds].
func _draw() -> void:
	draw_rect(Rect2(Vector2.ZERO, size), Color("030812"))
	var fit := minf(size.x / 1920.0, size.y / 1080.0)
	var margin := (size - Vector2(1920, 1080) * fit) / 2.0
	var t := seconds
	var shot := mini(int(t / 10.0), 5)
	var u := (t - shot * 10) / 10.0
	var zoom := 1.2 + 0.025 * u if shot == 1 else (1.05 if shot == 2 else 1.0)
	var focus := Vector2(820, 495) if shot == 1 else Vector2(960 + u * 12.0, 540)
	var base := margin + Vector2(960, 540) * fit - focus * fit * zoom
	draw_set_transform(base, 0, Vector2.ONE * fit * zoom)
	draw_rect(Rect2(-400, -300, 2720, 1680), Color("081a2a"))
	_layer(_city, Color(0.6, 0.7, 0.8))
	_layer(_city_lights, Color(0.7, 0.8, 0.8))
	if shot >= 2:
		_layer(_siege, Color.WHITE)
		_layer(_siege_lights, Color.WHITE)
	# Families remain protected behind barriers; movement is evacuation, never a casualty effect.
	draw_set_transform(base + Vector2(u * 70.0 if shot >= 4 else 0.0, 0) * fit, 0, Vector2.ONE * fit * zoom)
	_layer(_civilians, Color.WHITE)
	_layer(_civilian_lights, Color.WHITE)
	draw_set_transform(base, 0, Vector2.ONE * fit * zoom)
	_layer(_checkpoint, Color.WHITE)
	_layer(_lights, Color(1, 0.88 + sin(t * 2.0) * 0.06, 0.75))
	draw_rect(Rect2(1460, 350, 30, 470), Color(0.2, 0.8, 0.9, 0.2 + 0.04 * sin(t * 2.0)))
	for i in 16:
		draw_line(Vector2(1460, 365 + i * 28), Vector2(1490, 365 + i * 28), Color(0.3, 0.9, 1, 0.35), 2.0)
	# Quiet amber firelight and distant mortar flashes stay away from civilian silhouettes.
	for i in 6:
		var p := Vector2(70 + i * 335, 650 - (i % 2) * 150)
		draw_circle(p, 45 + sin(t * 4.0 + i) * 8.0, Color(1, 0.3, 0.06, 0.045))
		draw_colored_polygon(PackedVector2Array([p + Vector2(-12, 8), p + Vector2(-6, -24),
			p + Vector2(sin(t * 3.0 + i) * 8.0, -52), p + Vector2(12, 8)]), Color(1, 0.43, 0.1, 0.45))
	if shot == 2:
		var flash := pow(maxf(0.0, sin((t - 20.0) * 2.4)), 18.0)
		draw_circle(Vector2(1230, 440), 110, Color(1, 0.6, 0.25, flash * 0.5))
		draw_line(Vector2(1260, 490), Vector2(1180, 330), Color(0.6, 0.8, 1, flash), 4.0)
	if _poses != null:
		var x: float
		if t < 10.0:
			x = lerpf(370, 530, u)
		elif t < 40.0:
			x = 530.0
		elif t < 50.0:
			x = lerpf(530, 760, u)
		else:
			x = lerpf(760, 1090, u)
		var feet: float = 590.0 if t < 40.0 else (lerpf(590, 820, u) if t < 50.0 else 820.0)
		var pose := 0 if (t < 10.0 or t >= 50.0) else (1 if t < 40.0 else 2)
		var bob := sin(t * 10.0) * 3.0 if (t < 10.0 or t >= 40.0) else 0.0
		draw_texture_rect_region(_poses, Rect2(x - 205, feet - 358 + bob, 410, 410), Rect2(pose * 512, 0, 512, 512))
		if shot == 1 and u < 0.5 and _blade != null:
			# Only the secured hilt peeks from beneath the coat, rather than a combat draw.
			draw_texture_rect(_blade, Rect2(x - 15, feet - 155, 46, 46), false, Color(1, 1, 1, sin(u * 2.0 * PI)))
			draw_line(Vector2(x + 8, feet - 140), Vector2(x + 35, feet - 108), Color(0.5, 1, 1, sin(u * 2.0 * PI)), 4.0)
	if shot == 3:
		_draw_spire_projection(u)
	for i in 60:
		var p := Vector2(fposmod(i * 173 + t * (14 + i % 5), 1920.0), 1080.0 - fposmod(i * 79 + t * (22 + i % 4), 1080.0))
		draw_circle(p, 1.5, Color(1, 0.55, 0.18, 0.55))
	draw_set_transform(margin, 0, Vector2.ONE * fit)
	draw_rect(Rect2(0, 0, 1920, 90), Color(0, 0, 0, 0.85))
	draw_string(ThemeDB.fallback_font, Vector2(85, 58), WildfireText.get_text("UI_WILDFIRESTAGE__DRAW_D4E2C1BE", "CONTAINMENT ZONE 04 // ARRIVAL"),
		HORIZONTAL_ALIGNMENT_LEFT, -1, 24, CYAN)
	if shot == 5:
		draw_string(ThemeDB.fallback_font, Vector2(540, 230), WildfireText.get_text("UI_WILDFIRESTAGE__DRAW_55E6069D", "THE CONCRETE WILDFIRE"),
			HORIZONTAL_ALIGNMENT_LEFT, -1, 44, Color("edb66a"))
		draw_string(ThemeDB.fallback_font, Vector2(700, 270), WildfireText.get_text("UI_WILDFIRESTAGE__DRAW_B75DC7A7", "FOLLOW THE EVACUATION ROAD"),
			HORIZONTAL_ALIGNMENT_LEFT, -1, 22, CYAN)
	var fade := 1.0 - t if t < 1.0 else clampf(t - 59.0, 0.0, 1.0)
	draw_rect(Rect2(0, 0, 1920, 1080), Color(0, 0, 0, fade))
	draw_set_transform(Vector2.ZERO)


## Comms schematic: makes all three spires and their membrane connection readable without adding objectives.
func _draw_spire_projection(progress: float) -> void:
	draw_rect(Rect2(880, 210, 850, 430), Color(0.005, 0.025, 0.05, 0.95))
	draw_rect(Rect2(880, 210, 850, 430), CYAN, false, 2.0)
	draw_string(ThemeDB.fallback_font, Vector2(920, 265), WildfireText.get_text("UI_WILDFIRESTAGE_DRAWSPIREPROJECTION_D87F5668", "AXIOM-7 // BIOMETRIC NETWORK"),
		HORIZONTAL_ALIGNMENT_LEFT, -1, 24, CYAN)
	for i in 3:
		var p := Vector2(1000 + i * 250, 390)
		draw_rect(Rect2(p - Vector2(12, 45), Vector2(24, 90)), CYAN)
		draw_line(p + Vector2(0, 45), Vector2(1305, 540), CYAN, 2.0)
		draw_string(ThemeDB.fallback_font, p + Vector2(-45, -65),
			WildfireText.interpolate("UI_WILDFIRESTAGE_DRAWSPIREPROJECTION_8CFB0505", "SPIRE {0}", [i + 1]),
			HORIZONTAL_ALIGNMENT_LEFT, -1, 20, Color.WHITE)
	draw_rect(Rect2(1180, 530, 250, 18), Color(0.3, 0.9, 1, 0.5 + progress * 0.3))
	draw_string(ThemeDB.fallback_font, Vector2(1180, 590), WildfireText.get_text("UI_WILDFIRESTAGE_DRAWSPIREPROJECTION_E2DE08DC", "ENERGY MEMBRANE"),
		HORIZONTAL_ALIGNMENT_LEFT, -1, 22, CYAN)


## Composites an optional layer in the shared 1920 by 1080 native coordinate frame.
func _layer(texture: Texture2D, tint: Color) -> void:
	if texture != null:
		draw_texture_rect(texture, Rect2(0, 0, 1920, 1080), false, tint)
