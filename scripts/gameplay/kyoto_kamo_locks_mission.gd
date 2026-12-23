class_name KyotoKamoLocksMission
extends CityOperationMission
## City operation "The Kamo Locks" (Neo Kyoto): climb the lock wall by ferry, cross the sluice floor
## under a timed laser and a surge strip, destroy the control beacon and leave by the sluice gate.

## True once the lock control beacon is destroyed.
var beacon_destroyed := false
var _beacon: PalaceObjective
var _exit: PalaceObjective
var _sluice_gate: PalacePlatform


func operation_id() -> String:
	return "op_kyoto_kamo_locks"


func city_operation_title() -> String:
	return "The Kamo Locks"


func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 5900, 2120)


func start_position() -> Vector2:
	return Vector2(200.0, 600.0 - FEET_OFFSET)


func completion_line() -> String:
	return "OPERATION COMPLETE  /  THE KAMO LOCKS"


func intro_line() -> String:
	return "AXIOM-7: The occupation is holding the flood locks shut. Break their control beacon and the river runs free."


func shrines() -> Array:
	return [{"name": "CheckpointLocks", "position": Vector2(2400, 480)}, {"name": "CheckpointFloor", "position": Vector2(3700, 240)}]


func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	# Dock: open ground and one easy gap.
	add_platform(-100, 600, 900, 700)
	add_platform(980, 600, 500, 700)
	# Lock wall and ferry: the same mover spacing as Mission 1's sky ferry.
	add_platform(1480, 480, 360, 820)
	add_mover("LockFerry", Vector2(1880, 480), Vector2(240, 0), 5.5)
	add_platform(2320, 480, 520, 820, PalacePlatform.Surface.STONE, false, "LockTop")
	add_platform(2576, 276, 48, 28, PalacePlatform.Surface.STONE, false, "LaserBracket")
	# Two steps up to the sluice floor.
	add_platform(2840, 360, 300, 940)
	add_platform(3140, 240, 360, 1060)
	add_platform(3500, 240, 2300, 1060, PalacePlatform.Surface.STONE, false, "SluiceFloor")
	# The gate runs above the camera ceiling, so wall-jumping can't bypass it.
	_sluice_gate = add_platform(5200, world_bounds().position.y, 40, 240 - world_bounds().position.y, PalacePlatform.Surface.GATE, false, "SluiceGate")
	add_platform(5800, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")


func build_objectives() -> void:
	_beacon = PalaceObjective.new()
	_beacon.name = "LockBeacon"
	_beacon.kind = "Beacon"
	_beacon.position = Vector2(4800, 240)
	_beacon.neutralized.connect(_on_beacon_destroyed)
	actors.add_child(_beacon)
	_exit = PalaceObjective.new()
	_exit.name = "ExtractionGate"
	_exit.kind = "Exit"
	_exit.position = Vector2(5500, 240)
	actors.add_child(_exit)


func build_hazards() -> void:
	var laser: CyberLaserGrid2D = (load("res://scenes/gameplay/cyber_laser_grid_2d.tscn") as PackedScene).instantiate()
	laser.position = Vector2(2600, 304)
	laser.beam_length = 176.0
	laser.active_duration = 2.0
	laser.inactive_duration = 2.2
	actors.add_child(laser)
	var surge: CyberHazardFloor2D = (load("res://scenes/gameplay/cyber_hazard_floor_2d.tscn") as PackedScene).instantiate()
	surge.position = Vector2(3300, 232)
	surge.floor_width = 120.0
	surge.active_duration = 2.4
	surge.inactive_duration = 2.0
	actors.add_child(surge)


func spawn_enemies() -> void:
	var positions: Array[Vector2] = [Vector2(1150, 330), Vector2(2450, 210), Vector2(3300, -30), Vector2(4200, -40), Vector2(4600, -60), Vector2(4950, -70)]
	for i in positions.size():
		add_sentry("LockSentry%02d" % (i + 1), positions[i], 90.0 if i >= 3 else 70.0)


func update_mission() -> void:
	if beacon_destroyed and player.global_position.distance_to(_exit.global_position + Vector2(0, -80)) < 120.0:
		complete_mission()


func compute_objective() -> String:
	if beacon_destroyed:
		return "Leave through the sluice gate"
	return "Destroy the lock control beacon" if player.global_position.x > 3500.0 else "Follow the locks upstream"


## Opens the sluice gate once the beacon falls.
func _on_beacon_destroyed() -> void:
	beacon_destroyed = true
	_sluice_gate.open()
