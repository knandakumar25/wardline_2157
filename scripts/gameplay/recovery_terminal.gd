class_name RecoveryTerminal
extends Node2D
## A records console in the Names Without Numbers mission. Clicking or tapping it, once in range,
## commits its objective through the mission. The mission must provide: gameplay_suspended,
## player, progress (with has/can_complete) and commit_objective(id).

## Ledger id this terminal completes.
var objective: String = ""
## The owning mission (NamesWithoutNumbersMission).
var mission: Node
## Prompt caption.
var caption: String = "Recover original records"
var _holo_timer := 0.0


## True when the player is close enough to use the terminal.
func in_range() -> bool:
	return mission.player.global_position.distance_to(global_position + Vector2(0, -46)) < 135.0


## Commits the objective when allowed; true when the mission accepted it.
func try_interact() -> bool:
	return not mission.gameplay_suspended and in_range() and mission.commit_objective(objective)


## Lets a mouse click or screen touch on the console interact with it.
func _input(input: InputEvent) -> void:
	_observe_prompts(input)
	if not is_inside_tree() or mission.gameplay_suspended or not in_range():
		return
	var point := Vector2.ZERO
	if input is InputEventScreenTouch and input.pressed:
		point = input.position
	elif input is InputEventMouseButton and input.pressed and input.button_index == MOUSE_BUTTON_LEFT:
		point = input.position
	else:
		return
	var local := get_global_transform_with_canvas().affine_inverse() * point
	if Rect2(-70, -155, 140, 175).has_point(local) and try_interact():
		get_viewport().set_input_as_handled()


## Tells the prompt service which device was used (the live service is still the C# autoload
## until the final switch, so both spellings are tried).
func _observe_prompts(input: InputEvent) -> void:
	var service := get_node_or_null("/root/InputPromptService")
	if service != null:
		CyberShogun._call_either(service, "observe_input", [input])


## Animates the hologram.
func _process(delta: float) -> void:
	_holo_timer += delta
	queue_redraw()


## Draws the pedestal and a hologram that shows locked (amber), ready (cyan) or done (green).
func _draw() -> void:
	var done: bool = mission.progress.has(objective)
	var ready: bool = mission.progress.can_complete(objective)
	var state_color := Color("85dacb") if done else (Color.WHITE if ready else Color("e6a650"))
	draw_rect(Rect2(-34, -108, 68, 108), Color("101c29"))
	draw_rect(Rect2(-27, -96, 54, 40), state_color)
	draw_line(Vector2(-45, 0), Vector2(45, 0), state_color, 5.0)
	draw_rect(Rect2(-38, -12, 76, 12), Color("182635"))
	draw_line(Vector2(-34, -108), Vector2(34, -108), Color(state_color, 0.8), 2.0)
	var holo := Vector2(0, -145.0 + sin(_holo_timer * 3.0) * 3.0)
	if done:
		draw_arc(holo, 24.0, 0.0, TAU, 24, Color(Color("85dacb"), 0.7), 2.0)
		draw_line(holo + Vector2(-10, 0), holo + Vector2(-2, 8), Color("85dacb"), 2.5)
		draw_line(holo + Vector2(-2, 8), holo + Vector2(12, -8), Color("85dacb"), 2.5)
	elif ready:
		var pulse := 0.6 + 0.4 * sin(_holo_timer * 6.0)
		draw_arc(holo, 22.0, -0.8, 0.8, 16, Color(0, 0.94, 1, pulse), 2.0)
		draw_arc(holo, 22.0, PI - 0.8, PI + 0.8, 16, Color(0, 0.94, 1, pulse), 2.0)
		draw_circle(holo, 5.0, Color(1, 1, 1, pulse))
		if in_range():
			var expand := fposmod(_holo_timer * 35.0, 28.0)
			draw_arc(holo, 16.0 + expand, 0.0, TAU, 24, Color(0, 0.94, 1, (1.0 - expand / 28.0) * 0.5), 1.5)
	else:
		draw_arc(holo, 18.0, 0.0, TAU, 6, Color(Color("e6a650"), 0.75), 2.0)
		draw_rect(Rect2(holo + Vector2(-6, -6), Vector2(12, 12)), Color(Color("e6a650"), 0.5))
