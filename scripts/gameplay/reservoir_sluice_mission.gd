class_name ReservoirSluiceMission
extends BeaconOperationMission
## City operation "ReservoirSluice": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "side_op_floodgate_sluice"

func city_operation_title() -> String:
	return "Reservoir Sluice Defense"

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6000, 2120)

func start_position() -> Vector2:
	return Vector2(220, 360 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4850, -100)

func exit_position() -> Vector2:
	return Vector2(5650, -100)

func approach_objective() -> String:
	return "Cross the sluice walkway"

func beacon_objective() -> String:
	return "Destroy the sluice control beacon"

func beacon_zone_x() -> float:
	return 3700

func completion_line() -> String:
	return "OPERATION COMPLETE  /  RESERVOIR SLUICE DEFENSE"

func intro_line() -> String:
	return "AXIOM-7: The occupation is draining the reservoir through this sluice. Cross the walkway and cut the control beacon."

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(0, 360, 1500)
	add_platform(1440, 260, 600, 40)
	add_platform(1980, 120, 640, 40)
	add_platform(2560, 0, 700, 40)
	add_platform(3200, -100, 2740, 40)
	add_operation_gate(5280, -100)
	add_platform(5940, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(900, 60), Vector2(2300, -180), Vector2(3700, -340), Vector2(4300, -340)]
	for i in at.size():
		add_sentry("Sentry%02d" % (i + 1), at[i], 90 if i >= 2 else 70)
