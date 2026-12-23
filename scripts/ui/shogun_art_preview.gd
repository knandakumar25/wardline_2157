class_name ShogunArtPreview
extends Control
## Selection-screen animation preview for all six operatives; never writes campaign state. It plays
## the operative's SpriteCook frames (loaded through [OperativeVisuals]) and shows an empty stage
## while those are not made yet. Port of ShogunArtPreview.cs; it keeps its historical name because the
## selection scene and tests refer to it.

## Stable registry ID of the operative currently shown.
var active_operative_id := "cyber_shogun"
## Selected loadout slot, or -1 for ordinary movement and idle.
var current_ability_slot := -1
## Action currently being auditioned, independent of campaign state.
var current_action := "Idle"

var _frames: SpriteFrames
var _elapsed := 0.0
var _cyan := Color(0.25, 0.9, 1)


## True when the shown operative has SpriteCook frames to play.
func has_art() -> bool:
	return _frames != null


## Loads Cyber Shogun's frames, or null while they are not made yet.
func _ready() -> void:
	_frames = OperativeVisuals.try_load_frames("Cyber Shogun")
	mouse_filter = Control.MOUSE_FILTER_IGNORE


## Restarts the chosen preview action from its first frame.
func preview(action: String) -> void:
	current_action = action
	current_ability_slot = -1
	_elapsed = 0.0
	queue_redraw()


## Changes the preview body and resets motion without changing global selection or saves.
func set_operative(operative_name: String) -> void:
	var id := OperativeRegistry.get_profile(operative_name).id
	if id != active_operative_id:
		active_operative_id = id
		_frames = OperativeVisuals.try_load_frames(operative_name)
	preview("Idle")


## Routes a named loadout ability to its primary/secondary/dash/slam pose slot (0-3).
func preview_ability(ability_name: String, index: int) -> void:
	if index < 0 or index > 3:
		return
	preview(ability_name)
	current_ability_slot = index


## Advances visible previews and returns one-shot actions to idle.
func _process(delta: float) -> void:
	if not is_visible_in_tree():
		return
	_elapsed += delta
	if _elapsed > 1.6 and not (current_action in ["Idle", "Walk", "Run"]):
		preview("Idle")
	queue_redraw()


## Draws the floor line and, when the operative has frames, the chosen action on it.
func _draw() -> void:
	draw_rect(Rect2(Vector2.ZERO, size), Color("#101b2c"))
	var ground := size.y - 28.0
	draw_line(Vector2(12, ground), Vector2(size.x - 12, ground), _cyan.darkened(0.6), 2)
	if _frames != null:
		_draw_frames(ground)


## Plays the operative's frames for the chosen action. Walking reuses the run cycle at a slower
## cadence; parry and slam are visual prototypes built from existing animations plus shield and
## impact effects. Jumps and dashes add the same lift and travel as the campaign.
func _draw_frames(ground: float) -> void:
	# The branch below also follows non-Shogun loadout buttons without assuming their display
	# names match Cyber Shogun's ability names.
	var motion := current_action
	if active_operative_id != "cyber_shogun":
		match current_ability_slot:
			0: motion = "Katana"
			1: motion = "Kinetic Parry"
			2: motion = "Cyber Dash"
			3: motion = "Ground Slam"
	var animation := "idle"
	match motion:
		"Walk", "Run": animation = "running"
		"Jump", "Double jump": animation = "jumping"
		"Katana", "Kinetic Parry": animation = "sword_attack"
		"Martial strike": animation = "karate_attack"
		"Shogun's Flash", "Cyber Dash": animation = "blade_dash"
		"Ground Slam": animation = "jumping" if _elapsed < 0.6 else "karate_attack"
	var fps := 6.0 if current_action == "Walk" else (12.0 if current_action == "Run" else 8.0)
	var count := _frames.get_frame_count(animation)
	if count <= 0:
		return
	var is_loop := current_action in ["Idle", "Walk", "Run"]
	var frame := (int(_elapsed * fps) % count) if is_loop else mini(int(_elapsed * fps), count - 1)
	# Hold the raised blade while the parry barrier is active.
	if motion == "Kinetic Parry":
		frame = 0
	var lift := 0.0
	var offset := 0.0
	var t := clampf(_elapsed / 1.2, 0.0, 1.0)
	if current_action == "Jump" or current_action == "Double jump":
		lift = sin(t * PI) * 90.0
		if current_action == "Double jump":
			lift += absf(sin(t * TAU)) * 35.0
	if motion == "Shogun's Flash" or motion == "Cyber Dash":
		offset = (clampf(_elapsed * 3.0, 0.0, 1.0) - 0.5) * size.x * 0.35
	if motion == "Ground Slam":
		lift = sin(_elapsed / 0.6 * PI) * 90.0 if _elapsed < 0.6 else 0.0
		if _elapsed >= 0.6:
			draw_arc(Vector2(size.x / 2.0, ground - 5.0), 20.0 + (_elapsed - 0.6) * 90.0, PI, TAU, 32,
				Color(_cyan, maxf(0.0, 1.5 - _elapsed)), 3.0, true)
	# All frames share a 256px canvas and a foot baseline at y=224. Keep that anchor fixed so
	# changing silhouettes cannot recenter the body.
	var side := minf(size.x * 0.70, minf(410.0, size.y * 0.85))
	draw_texture_rect(_frames.get_frame_texture(animation, frame),
		Rect2((size.x - side) / 2.0 + offset, ground - side * 0.875 - lift, side, side), false)
	if motion == "Kinetic Parry":
		draw_arc(Vector2(size.x / 2.0 + side * 0.12, ground - side * 0.38), side * 0.26, -PI / 2.0, PI / 2.0, 32, _cyan, 4.0, true)
