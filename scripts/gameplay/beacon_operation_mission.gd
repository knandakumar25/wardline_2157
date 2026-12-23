class_name BeaconOperationMission
extends CityOperationMission
## A city operation with one goal: destroy the control beacon, which opens the operation gate, then
## reach the exit. Subclasses supply positions, texts, geometry and enemies.

## True once the beacon is destroyed.
var beacon_destroyed := false
var _beacon: PalaceObjective
var _exit: PalaceObjective
var _gate: PalacePlatform


## Beacon position.
func beacon_position() -> Vector2:
	return Vector2.ZERO


## Exit position.
func exit_position() -> Vector2:
	return Vector2.ZERO


## Objective text before the beacon zone.
func approach_objective() -> String:
	return ""


## Objective text inside the beacon zone.
func beacon_objective() -> String:
	return ""


## X beyond which the beacon objective is shown.
func beacon_zone_x() -> float:
	return 0.0


## Solid ground from [param top] down to the world's floor.
func ground(x: float, top: float, width: float, surface: PalacePlatform.Surface = PalacePlatform.Surface.STONE) -> PalacePlatform:
	return add_platform(x, top, width, 1400.0 - top, surface)


## The gate that opens when the beacon is destroyed; it reaches above the camera ceiling.
func add_operation_gate(x: float, floor_top: float) -> void:
	_gate = add_platform(x, world_bounds().position.y, 40.0, floor_top - world_bounds().position.y, PalacePlatform.Surface.GATE, false, "OperationGate")


## A laser on a bracket that pulses on a 2.0 s / 2.2 s cycle.
func add_timed_laser(x: float, floor_top: float) -> void:
	add_platform(x - 24.0, floor_top - 204.0, 48.0, 28.0, PalacePlatform.Surface.STONE, false, "LaserBracket")
	var laser: CyberLaserGrid2D = (load("res://scenes/gameplay/cyber_laser_grid_2d.tscn") as PackedScene).instantiate()
	laser.position = Vector2(x, floor_top - 176.0)
	laser.beam_length = 176.0
	laser.active_duration = 2.0
	laser.inactive_duration = 2.2
	actors.add_child(laser)


## An electrified floor strip.
func add_surge(x: float, floor_top: float, width: float) -> void:
	var surge: CyberHazardFloor2D = (load("res://scenes/gameplay/cyber_hazard_floor_2d.tscn") as PackedScene).instantiate()
	surge.position = Vector2(x, floor_top - 8.0)
	surge.floor_width = width
	surge.active_duration = 2.4
	surge.inactive_duration = 2.0
	actors.add_child(surge)


## Creates the beacon and the exit.
func build_objectives() -> void:
	_beacon = PalaceObjective.new()
	_beacon.name = "OperationBeacon"
	_beacon.kind = "Beacon"
	_beacon.position = beacon_position()
	_beacon.neutralized.connect(func() -> void:
		beacon_destroyed = true
		_gate.open())
	actors.add_child(_beacon)
	_exit = PalaceObjective.new()
	_exit.name = "ExtractionGate"
	_exit.kind = "Exit"
	_exit.position = exit_position()
	actors.add_child(_exit)


## Completes the operation when the player reaches the exit after the beacon fell.
func update_mission() -> void:
	if beacon_destroyed and player.global_position.distance_to(_exit.global_position + Vector2(0, -80)) < 120.0:
		complete_mission()


## The current objective line.
func compute_objective() -> String:
	if beacon_destroyed:
		return "Reach the exit"
	return beacon_objective() if player.global_position.x > beacon_zone_x() else approach_objective()
