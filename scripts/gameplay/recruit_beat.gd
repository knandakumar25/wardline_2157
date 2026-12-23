class_name RecruitBeat
extends Node2D
## A story beat where a new operative joins the squad. Walking into its trigger zone unlocks the
## operative, queues their dialogue and shows an ability lesson prompt; using the ability (or
## meeting the lesson condition) completes it. The level (CodeLevel) must provide: player,
## show_dialogue(line, seconds), show_prompt(text) and hide_prompt().

## Raised once when the lesson is completed.
signal lesson_completed

## Optional Callable returning bool: false blocks recruitment for now.
var recruitment_condition: Callable = Callable()
## Optional Callable returning bool: false blocks lesson completion for now.
var lesson_condition: Callable = Callable()
## The operative who joins.
var operative: String = "Oceanus"
## Dialogue lines queued at recruitment.
var lines: Array[String] = []
## Horizontal trigger half-width in pixels.
var trigger_radius: float = 140.0
## True once recruited.
var triggered: bool = false
## True once the lesson is done.
var completed: bool = false
## The owning level.
var level: Node
var _time := 0.0
var _prompt_timeout := 0.0
var _player: CyberShogun
var _using_touch := false


## The ability's display name and fallback hint for a tag.
static func describe(tag: String) -> Array[String]:
	match tag:
		LevelCatalog.PARRY: return ["KINETIC PARRY", "press Q just as an enemy shot lands to throw it back"]
		LevelCatalog.DOUSE: return ["TIDAL TORRENT", "face the flames and press Q to put them out"]
		LevelCatalog.SLAM: return ["TECTONIC SLAM", "stand beside heavy rubble and press Q to shatter it"]
		LevelCatalog.RESONATE: return ["HARMONIC PULSE", "press Q near a sonic lock to open it"]
		LevelCatalog.PHASE: return ["PHASE BLINK", "press Q to slip through lasers and hazards"]
	return ["SOLAR BULWARK", "press Q to absorb heat and incoming fire"]


## The live prompt service (still the C# autoload until the final switch), or null.
func _prompts() -> Node:
	return get_node_or_null("/root/InputPromptService")


## True while the last input came from a controller.
func _using_pad() -> bool:
	var service := _prompts()
	if service == null:
		return false
	return service.get("is_gamepad") == true or service.get("is_gamepad") == true


## Tracks whether the last deliberate input was touch, so prompts name the right control.
func _input(input: InputEvent) -> void:
	var service := _prompts()
	if service != null:
		CyberShogun._call_either(service, "observe_input", [input])
	if input is InputEventScreenTouch:
		_using_touch = true
	elif InputPromptBinding.deliberate_non_touch(input):
		_using_touch = false


## Finds the player, hides the beat if its lesson was already seen, else listens for the ability.
func _ready() -> void:
	_player = level.player
	if OperativeRoster.current().lesson_seen(operative):
		triggered = true
		completed = true
		visible = false
	else:
		_player.ability_used.connect(_on_ability_used)


## Triggers on approach, then keeps the lesson prompt fresh until its timeout.
func _physics_process(delta: float) -> void:
	_time += delta
	queue_redraw()
	if completed or _player == null:
		return
	if not triggered:
		var offset := _player.global_position - global_position
		if absf(offset.x) <= trigger_radius and absf(offset.y) <= 400.0:
			trigger()
		return
	_prompt_timeout -= delta
	_refresh_prompt()
	if _prompt_timeout <= 0.0:
		level.hide_prompt()


## Unlocks the operative and queues the whole conversation once.
func trigger() -> void:
	if triggered:
		return
	if recruitment_condition.is_valid() and recruitment_condition.call() == false:
		return
	triggered = true
	OperativeRoster.current().unlock(operative)
	# The whole conversation is queued now so finishing the lesson early cannot discard a later line.
	for line in lines:
		level.show_dialogue(line, 6.0)
	_prompt_timeout = 45.0
	_refresh_prompt()
	print("RecruitBeat: %s joins the squad" % operative)


## Shows the lesson (active operative) or the swap-then-lesson prompt.
func _refresh_prompt() -> void:
	var tag := OperativeRoster.ability_tag_of(operative)
	var info := describe(tag)
	var ability_name := info[0]
	var hint := info[1]
	var pad := _using_pad()
	var binding := ""
	if _using_touch:
		binding = WildfireText.get_text("WF_TOUCH_ABILITY", "Ability")
	elif pad:
		binding = InputPromptBinding.marked_binding("karate")
	else:
		binding = WildfireText.binding("karate", false)
	hint = WildfireText.get_text("ABILITY_HINT_" + tag.to_upper(), hint.replace("Q", "{ability}")).replace("{ability}", binding)
	ability_name = WildfireText.get_text("ABILITY_NAME_" + tag.to_upper(), ability_name)
	if _player.active_profile.display_name == OperativeRoster.normalize(operative):
		level.show_prompt("%s: %s" % [ability_name, hint])
		return
	var slot := OperativeRoster.ROSTER_ORDER.find(OperativeRoster.normalize(operative)) + 1
	var swap := ""
	if _using_touch:
		swap = WildfireText.get_text("WF_TOUCH_SWAP", "Squad")
	else:
		swap = InputPromptBinding.marked_binding("squad_next") + ("" if pad else " / " + InputPromptBinding.binding_text("squad_slot_%d" % slot))
	var template := WildfireText.get_text("RECRUIT_SWAP_PROMPT", "{operative} JOINED - {swap}: swap, then {name}: {hint}")
	level.show_prompt(template.replace("{operative}", operative.to_upper()).replace("{swap}", swap).replace("{name}", ability_name).replace("{hint}", hint))


## Completes the lesson when the recruit's own ability is used and the lesson condition allows.
func _on_ability_used(tag: String) -> void:
	if not triggered or completed:
		return
	if _player.active_profile.display_name != OperativeRoster.normalize(operative) or tag != OperativeRoster.ability_tag_of(operative):
		return
	if lesson_condition.is_valid() and lesson_condition.call() == false:
		return
	_complete_lesson()


## For lessons that succeed through an outcome (for example, a gate cleared) rather than the key press.
func check_lesson_success() -> void:
	if triggered and not completed and lesson_condition.is_valid() and lesson_condition.call() == true:
		_complete_lesson()


## Records the lesson as seen, closes the prompt and hides the beacon.
func _complete_lesson() -> void:
	completed = true
	OperativeRoster.current().mark_lesson_seen(operative)
	level.hide_prompt()
	level.show_dialogue(WildfireText.get_text("RECRUIT_LESSON_COMPLETE", "Ability ready. Swap operatives using your squad controls."), 5.0)
	lesson_completed.emit()
	visible = false


## Disconnects from the player's ability signal.
func _exit_tree() -> void:
	if is_instance_valid(_player) and _player.ability_used.is_connected(_on_ability_used):
		_player.ability_used.disconnect(_on_ability_used)


## A themed light column and ring mark the recruit until they join.
func _draw() -> void:
	if triggered:
		return
	var colour := OperativeRegistry.get_profile(operative).theme_color
	var pulse := 1.0 + sin(_time * 3.0) * 0.12
	for i in 4:
		draw_rect(Rect2(-14 - i * 6, -420, 28 + i * 12, 420), Color(colour, 0.07 * pulse))
	draw_circle(Vector2(0, -60), 26.0 * pulse, Color(colour, 0.35))
	draw_arc(Vector2(0, -60), 40.0 * pulse, 0.0, TAU, 36, Color(colour, 0.8), 3.0)
