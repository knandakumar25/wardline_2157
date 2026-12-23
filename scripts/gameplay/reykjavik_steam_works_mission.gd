class_name ReykjavikSteamWorksMission
extends BeaconOperationMission
## City operation "ReykjavikSteamWorks": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "op_reykjavik"

func city_operation_title() -> String:
	return "The Steam Works"

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6000, 2120)

func start_position() -> Vector2:
	return Vector2(220, 360 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4850, -320)

func exit_position() -> Vector2:
	return Vector2(5650, -320)

func approach_objective() -> String:
	return "Cross the steam works"

func beacon_objective() -> String:
	return "Destroy the works' control beacon"

func beacon_zone_x() -> float:
	return 3750

func completion_line() -> String:
	return "OPERATION COMPLETE  /  THE STEAM WORKS"

func intro_line() -> String:
	return "AXIOM-7: They are bleeding the field's heat into something we cannot see. Reach the control tower and cut the beacon."

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(0, 360, 2000)
	add_platform(1920, 220, 700, 40)
	add_platform(2540, 60, 760, 40)
	add_platform(3220, -120, 700, 40)
	add_platform(3840, -280, 2100, 40)
	add_operation_gate(5280, -280)
	add_platform(5940, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(1000, 60), Vector2(2300, -100), Vector2(3700, -440), Vector2(4500, -580)]
	for i in at.size():
		add_sentry("Sentry%02d" % (i + 1), at[i], 90 if i >= 2 else 70)
