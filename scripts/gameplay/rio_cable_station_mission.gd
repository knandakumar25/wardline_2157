class_name RioCableStationMission
extends BeaconOperationMission
## City operation "RioCableStation": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "op_rio"

func city_operation_title() -> String:
	return "The Cable Car Station"

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6000, 2120)

func start_position() -> Vector2:
	return Vector2(220, 360 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4800, -280)

func exit_position() -> Vector2:
	return Vector2(5650, -280)

func approach_objective() -> String:
	return "Climb the cable car station"

func beacon_objective() -> String:
	return "Destroy the station's control beacon"

func beacon_zone_x() -> float:
	return 3700

func completion_line() -> String:
	return "OPERATION COMPLETE  /  THE CABLE CAR STATION"

func intro_line() -> String:
	return "AXIOM-7: The occupation is running the hill's cable cars from this station. Get to the top and cut the control beacon."

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(0, 360, 1600)
	add_platform(1560, 200, 780, 40)
	add_platform(2280, 40, 860, 40)
	add_platform(3080, -160, 860, 40)
	add_platform(3880, -240, 2060, 40)
	add_operation_gate(5280, -240)
	add_platform(5940, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(900, 60), Vector2(2000, -100), Vector2(3500, -460), Vector2(4400, -540)]
	for i in at.size():
		add_sentry("Sentry%02d" % (i + 1), at[i], 90 if i >= 2 else 70)
