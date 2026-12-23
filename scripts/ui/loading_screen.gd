extends Control
## Manages the asynchronous transition between game scenes: threaded loading with a progress bar
## and fades. Port of LoadingScreen.cs. Deliberately has no class_name (the C# class of the same
## name still exists until the final switch); GDScript callers use
## [code]const LoadingScreen := preload("res://scripts/ui/loading_screen.gd")[/code] and
## [code]LoadingScreen.load_scene(tree, path)[/code], which works with either script on the scene.

## The scene to load. Set by [method load_scene].
@export var target_scene_path: String = ""

var _progress_bar: ProgressBar
var _status_label: Label
var _fade_overlay: ColorRect
var _fade_duration := 0.3
var _loading_started := false
var _last_percent := 0


## Resolves the controls, sets the title art and starts the threaded load.
func _ready() -> void:
	_progress_bar = get_node("CenterContainer/MainPanel/VBoxContainer/ProgressBar")
	_status_label = get_node("CenterContainer/MainPanel/VBoxContainer/StatusLabel")
	_fade_overlay = get_node("FadeOverlay")
	var loading_label := get_node_or_null("CenterContainer/MainPanel/VBoxContainer/LoadingLabel") as Label
	if loading_label != null:
		loading_label.text = "INITIALIZING SYSTEM..."
	_refresh_title_logo()
	if target_scene_path.is_empty():
		push_error("No target scene path set for loading screen")
		return
	# Start black and fade in to reveal the progress bar.
	_fade_overlay.modulate.a = 1.0
	_fade_in()
	if ResourceLoader.load_threaded_request(target_scene_path) == OK:
		_loading_started = true
		_status_label.text = "Loading scene..."
	else:
		push_error("Failed to start loading: " + target_scene_path)
		_status_label.text = "Error: Failed to start loading"


## Refreshes the branding when the language changes, without restarting the load.
func _notification(what: int) -> void:
	if what != NOTIFICATION_TRANSLATION_CHANGED or not is_node_ready():
		return
	_refresh_title_logo()
	if _loading_started:
		_update_progress_text(_last_percent)


## Remembers the percentage so a locale change can redraw it, then shows the translated text.
func _update_progress_text(percent: int) -> void:
	_last_percent = percent
	_status_label.text = WildfireText.interpolate("UI_LOADING_PROGRESS", "{0}{1}%",
		[WildfireText.key_value("Loading... ", "Loading... "), percent])


## Shows the localized title banner if its art exists.
func _refresh_title_logo() -> void:
	var banner := get_node_or_null("CenterContainer/MainPanel/VBoxContainer/TitleLogoBanner") as TextureRect
	var path := TitleLogo.get_localized_title_2d_path()
	if banner != null and ResourceLoader.exists(path):
		banner.texture = load(path)


## Fades from black to clear.
func _fade_in() -> void:
	_fade_overlay.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var tween := create_tween()
	tween.tween_property(_fade_overlay, "modulate:a", 0.0, _fade_duration)
	tween.tween_callback(func() -> void:
		if _fade_overlay != null:
			_fade_overlay.visible = false)


## Polls the threaded request and updates progress, or starts the final transition.
func _process(_delta: float) -> void:
	if target_scene_path.is_empty() or not _loading_started:
		return
	var progress: Array = []
	match ResourceLoader.load_threaded_get_status(target_scene_path, progress):
		ResourceLoader.THREAD_LOAD_INVALID_RESOURCE:
			_status_label.text = "Error: Invalid resource"
			push_error("Failed to load scene: " + target_scene_path)
			_loading_started = false
		ResourceLoader.THREAD_LOAD_IN_PROGRESS:
			if progress.size() > 0:
				var p: float = progress[0]
				_progress_bar.value = p * 100.0
				_update_progress_text(int(p * 100.0))
		ResourceLoader.THREAD_LOAD_FAILED:
			_status_label.text = "Error: Loading failed"
			push_error("Failed to load scene: " + target_scene_path)
			_loading_started = false
		ResourceLoader.THREAD_LOAD_LOADED:
			_progress_bar.value = 100.0
			_status_label.text = "Complete!"
			_loading_started = false
			_finish()


## Takes the loaded scene, pauses briefly, fades to black and switches to it.
func _finish() -> void:
	var packed := ResourceLoader.load_threaded_get(target_scene_path) as PackedScene
	if packed == null:
		push_error("Failed to retrieve loaded scene: " + target_scene_path)
		return
	await get_tree().create_timer(0.3).timeout
	_fade_overlay.visible = true
	_fade_overlay.mouse_filter = Control.MOUSE_FILTER_STOP
	var tween := create_tween()
	tween.tween_property(_fade_overlay, "modulate:a", 1.0, _fade_duration)
	await tween.finished
	get_tree().change_scene_to_packed(packed)


## Starts a scene transition through the loading screen: instantiates it, sets the target and
## replaces the current scene. Works while the scene still carries the C# script or the GDScript one.
static func load_scene(tree: SceneTree, scene_path: String) -> void:
	var screen: Node = load("res://scenes/main_menu/loading_screen.tscn").instantiate()
	# The C# script exports TargetScenePath, this one target_scene_path; set whichever exists.
	if "TargetScenePath" in screen:
		screen.set("target_scene_path", scene_path)
	else:
		screen.set("target_scene_path", scene_path)
	tree.root.add_child(screen)
	tree.current_scene.queue_free()
	tree.current_scene = screen
