extends SceneTree
## Run with: godot --headless --path . --script tests/test_game_manager.gd
## Exercises a fresh manager; configured project autoloads also run on startup.

var _failures: int = 0
var _emitted_states: Array[int] = []


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var manager_script: GDScript = load("res://scripts/managers/GameManager.cs")
	if manager_script == null or not manager_script.can_instantiate():
		push_error("GameManager script could not be loaded.")
		quit(1)
		return
	var manager = manager_script.new()
	root.add_child(manager)
	manager.StateChanged.connect(func(new_state: int) -> void:
		_emitted_states.append(new_state)
		_check(manager.CurrentState == new_state, "State must update before signal emission.")
	)

	_check(manager.CurrentState == manager_script.State.MAIN_MENU, "Default state must be MAIN_MENU.")
	_check(manager.PlayerUsername == "", "Default username must be empty.")
	_check(manager.PlayerLevel == 1, "Default player level must be 1.")
	manager.PlayerUsername = "CyberShogun"
	manager.PlayerLevel = 7
	manager.SetGameState(manager_script.State.MAIN_MENU)
	_check(_emitted_states.is_empty(), "Setting the initial state again must not emit a change.")

	var expected_states: Array[int] = [
		manager_script.State.STORY_INTRO,
		manager_script.State.GAMEPLAY,
		manager_script.State.PAUSED,
		manager_script.State.GAMEPLAY,
		manager_script.State.GAME_OVER,
		manager_script.State.MAIN_MENU,
	]
	for next_state in expected_states:
		manager.SetGameState(next_state)
		_check(manager.CurrentState == next_state, "Requested state must become current.")
		var event_count: int = _emitted_states.size()
		manager.SetGameState(next_state)
		_check(_emitted_states.size() == event_count, "Repeated states must not emit duplicate events.")
	_check(_emitted_states == expected_states, "Transitions must emit once, in order.")
	_check(manager.PlayerUsername == "CyberShogun", "Username must persist across transitions.")
	_check(manager.PlayerLevel == 7, "Player level must persist across transitions.")

	# Dynamic calls exercise invalid enum input from external callers.
	manager.call("SetGameState", -1)
	manager.call("SetGameState", 999)
	_check(manager.CurrentState == manager_script.State.MAIN_MENU, "Unknown states must not corrupt current state.")
	_check(_emitted_states == expected_states, "Unknown states must not emit state changes.")

	paused = true
	_check(manager.can_process(), "Manager must remain available while the scene tree is paused.")
	manager.SetGameState(manager_script.State.PAUSED)
	manager.SetGameState(manager_script.State.GAMEPLAY)
	_check(manager.CurrentState == manager_script.State.GAMEPLAY, "Manager must accept transitions while paused.")
	paused = false
	manager.free()
	if _failures == 0:
		print("GameManager checks passed.")
	quit(0 if _failures == 0 else 1)


func _check(condition: bool, message: String) -> void:
	if not condition:
		_failures += 1
		push_error(message)
