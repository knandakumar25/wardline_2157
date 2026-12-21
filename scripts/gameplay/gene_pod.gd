class_name GenePod
extends Node2D
## A captive operative's gene pod in Cyber Grave. Pressing attack (or clicking/tapping it) in range
## liberates the captive through the mission. The mission must provide: gameplay_suspended, player,
## progress (has/can_complete) and commit_objective(id).

## Ledger id this pod completes.
var objective: String = ""
## The owning mission (CyberGraveMission).
var mission: Node
## Prompt caption.
var caption: String = "Liberate captive operative"
var _timer := 0.0
var _bubble_ys: Array[float] = [-30.0, -60.0, -90.0, -120.0]
var _bubble_xs: Array[float] = [-10.0, 8.0, -6.0, 12.0]


## True when the player is close enough.
func in_range() -> bool:
	return mission != null and mission.player != null \
		and mission.player.global_position.distance_to(global_position + Vector2(0, -46)) < 140.0


## The live prompt service (a C# autoload until the final switch), or null.
func _prompts() -> Node:
	return get_node_or_null("/root/InputPromptService")


## True while the last input came from a controller.
func _using_pad() -> bool:
	var service := _prompts()
	return service != null and service.get("is_gamepad") == true or (service != null and service.get("is_gamepad") == true)


## Pixel art look.
func _ready() -> void:
	texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST


## Animates the rising bubbles.
func _process(delta: float) -> void:
	_timer += delta
	for i in _bubble_ys.size():
		_bubble_ys[i] -= delta * (25.0 + i * 10.0)
		if _bubble_ys[i] < -135.0:
			_bubble_ys[i] = -25.0
	queue_redraw()


## Liberates the captive when allowed; true when the mission accepted it.
func try_liberate() -> bool:
	if mission == null or mission.gameplay_suspended or not in_range():
		return false
	return mission.commit_objective(objective)


## Attack key, a click or a touch inside the pod liberates the captive.
func _input(input: InputEvent) -> void:
	var service := _prompts()
	if service != null:
		CyberShogun._call_either(service, "observe_input", [input])
	if not is_inside_tree() or mission == null or mission.gameplay_suspended or not in_range():
		return
	if input.is_action_pressed("attack") and not input.is_echo() and try_liberate():
		get_viewport().set_input_as_handled()
		Input.action_release("attack")
		return
	var point := Vector2.ZERO
	if input is InputEventScreenTouch and input.pressed:
		point = input.position
	elif input is InputEventMouseButton and input.pressed and input.button_index == MOUSE_BUTTON_LEFT:
		point = input.position
	else:
		return
	var local := get_global_transform_with_canvas().affine_inverse() * point
	if Rect2(-45, -150, 90, 160).has_point(local) and try_liberate():
		get_viewport().set_input_as_handled()


## Draws the pod: cylinder, fluid, captive, or shattered glass once freed, plus the prompt.
func _draw() -> void:
	var done: bool = mission != null and mission.progress.has(objective)
	var ready: bool = mission != null and mission.progress.can_complete(objective)
	var fluid := Color(0.2, 0.9, 0.7, 0.35) if done else (Color(0.0, 1.0, 0.6, 0.55) if ready else Color(0.9, 0.4, 0.1, 0.45))
	var metal := Color("14222e")
	var rim := Color("85dacb") if done else (Color("00ff99") if ready else Color("e6a650"))
	draw_rect(Rect2(-42, -16, 84, 16), metal)
	draw_line(Vector2(-46, 0), Vector2(46, 0), rim, 4.0)
	var glass := Rect2(-32, -135, 64, 120)
	draw_rect(glass, Color(0.05, 0.15, 0.18, 0.75))
	draw_rect(glass, fluid)
	draw_rect(Rect2(-38, -150, 76, 16), metal)
	draw_line(Vector2(-36, -150), Vector2(36, -150), rim, 2.0)
	for y in range(-110, -49, 30):
		draw_line(Vector2(-34, y), Vector2(34, y), Color(rim, 0.7), 2.5)
	if not done:
		for i in _bubble_ys.size():
			draw_circle(Vector2(_bubble_xs[i], _bubble_ys[i]), 2.5, Color(1, 1, 1, 0.6))
		CampaignArtwork.draw_civilian(self, Vector2(0, -58), 49.0)
	else:
		draw_line(Vector2(-18, -120), Vector2(12, -70), Color(1, 1, 1, 0.8), 1.5)
		draw_line(Vector2(12, -70), Vector2(-4, -40), Color(1, 1, 1, 0.7), 1.5)
		draw_arc(Vector2(0, -75), 18.0, 0.0, TAU, 20, Color("85dacb"), 2.0)
	if in_range() and ready and not done:
		var pad := _using_pad()
		var glyph := ""
		var service := _prompts()
		if pad and service != null:
			for token in service.call("tokens", "attack", true) if service.has_method("tokens") else []:
				if token != null and token.get("glyph_path") != null:
					glyph = str(token.get("glyph_path"))
					break
		var texture: Texture2D = ResourceLoader.load(glyph) as Texture2D if glyph != "" else null
		if texture != null:
			draw_texture_rect(texture, Rect2(-100, -210, 22, 22), false)
			draw_string(ThemeDB.fallback_font, Vector2(-74, -192), "// " + caption, HORIZONTAL_ALIGNMENT_LEFT, -1, 15, rim)
		else:
			draw_string(ThemeDB.fallback_font, Vector2(-100, -192), WildfireText.binding("attack", pad) + " // " + caption, HORIZONTAL_ALIGNMENT_LEFT, -1, 15, rim)
		var pulse := 0.7 + 0.3 * sin(_timer * 8.0)
		draw_arc(Vector2(0, -170), 12.0, 0.0, TAU, 16, Color(0, 1, 0.8, pulse), 2.0)
