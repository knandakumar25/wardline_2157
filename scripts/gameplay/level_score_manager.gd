class_name LevelScoreManager
extends Node
## Per-level scoring (the scene node the C# version called "GameManager"; the GameManager autoload is a different script, managers/GameManager.gd), plus the water kill-plane.
## Port of GameManager.cs, including its snake_case wrappers GDScript scenes already call.

## Score for the active level.
@export var points: int = 0

var _points_label: Label
var _is_reloading := false


## Finds the legacy points label (unique name %PointsLabel) and shows the score.
func _ready() -> void:
	_points_label = get_node_or_null("%PointsLabel")
	if _points_label != null:
		_points_label.text = tr("Points") + ": " + str(points)


## Stores the current points in the active session. [param level_name] is "level3" style.
func save_score(level_name: String) -> void:
	var sessions := get_node_or_null("/root/SessionManager")
	if sessions == null or int(sessions.get("current_session_id")) <= 0:
		return
	var level_num := 1
	if level_name.begins_with("level") and level_name.substr(5).is_valid_int():
		level_num = int(level_name.substr(5))
	sessions.call("update_session", int(sessions.get("current_session_id")), level_num, points, 0)


## Adds a point and updates the label.
func add_point() -> void:
	points += 1
	if _points_label != null:
		_points_label.text = tr("Points") + ": " + str(points)


## Receiver for the water hazard's body_entered: reloads the scene once when a character falls in.
func _on_water_body_entered(body: Node2D) -> void:
	if _is_reloading:
		return
	if body is CharacterBody2D:
		_is_reloading = true
		# Deferred so the tree is not changed during a physics callback.
		get_tree().reload_current_scene.call_deferred()
