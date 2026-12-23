class_name StormObservatoryMission
extends BeaconOperationMission
## City operation "StormObservatory": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "side_op_storm_observatory"

func city_operation_title() -> String:
	return "Storm Observatory Raid"

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6000, 2120)

func start_position() -> Vector2:
	return Vector2(220, 360 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4900, -340)

func exit_position() -> Vector2:
	return Vector2(5650, -340)

func approach_objective() -> String:
	return "Climb to the observatory"

func beacon_objective() -> String:
	return "Destroy the observatory's control beacon"

func beacon_zone_x() -> float:
	return 3800

func completion_line() -> String:
	return "OPERATION COMPLETE  /  STORM OBSERVATORY RAID"

func intro_line() -> String:
	return "AXIOM-7: The dome is aiming a weather weapon at the city. Climb to the roof and cut the control beacon."

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(0, 360, 1300)
	add_platform(1240, 240, 520, 40)
	add_platform(1700, 100, 520, 40)
	add_platform(2160, -40, 560, 40)
	add_platform(2680, -180, 600, 40)
	add_platform(3220, -340, 2720, 40)
	add_timed_laser(4300, -340)
	add_operation_gate(5280, -340)
	add_platform(5940, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(800, 60), Vector2(2400, -340), Vector2(3700, -640), Vector2(4600, -640)]
	for i in at.size():
		add_sentry("Sentry%02d" % (i + 1), at[i], 90 if i >= 2 else 70)
