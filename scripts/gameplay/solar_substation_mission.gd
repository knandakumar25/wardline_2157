class_name SolarSubstationMission
extends BeaconOperationMission
## City operation "SolarSubstation": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "side_op_solar_station_purge"

func city_operation_title() -> String:
	return "Solar Substation Purge"

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6000, 2120)

func start_position() -> Vector2:
	return Vector2(220, 340 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4950, -260)

func exit_position() -> Vector2:
	return Vector2(5650, -260)

func approach_objective() -> String:
	return "Cross the solar field"

func beacon_objective() -> String:
	return "Destroy the substation's control beacon"

func beacon_zone_x() -> float:
	return 3900

func completion_line() -> String:
	return "OPERATION COMPLETE  /  SOLAR SUBSTATION PURGE"

func intro_line() -> String:
	return "AXIOM-7: Drones are taking over the substation. Cross the panel field and cut the control beacon."

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(0, 340, 1700)
	add_platform(1640, 220, 800, 40)
	add_platform(2380, 80, 700, 40)
	add_timed_laser(2900, 80)
	add_platform(3020, -100, 700, 40)
	add_platform(3660, -260, 2280, 40)
	add_operation_gate(5280, -260)
	add_platform(5940, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(900, 40), Vector2(2000, -80), Vector2(3400, -400), Vector2(4400, -560)]
	for i in at.size():
		add_sentry("Sentry%02d" % (i + 1), at[i], 90 if i >= 2 else 70)
