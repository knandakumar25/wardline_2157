class_name MothershipGrowthSpireMission
extends BeaconOperationMission
## City operation "MothershipGrowthSpire": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "op_mothership_2"

func city_operation_title() -> String:
	return "The Growth Spire Core"

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6000, 2120)

func start_position() -> Vector2:
	return Vector2(220, 360 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4850, -300)

func exit_position() -> Vector2:
	return Vector2(5650, -300)

func approach_objective() -> String:
	return "Climb the growth spire"

func beacon_objective() -> String:
	return "Destroy the spire's control beacon"

func beacon_zone_x() -> float:
	return 3750

func completion_line() -> String:
	return "OPERATION COMPLETE  /  THE GROWTH SPIRE CORE"

func intro_line() -> String:
	return "AXIOM-7: The spire feeds the Collective's engines. Climb through the garden decks and cut the control beacon."

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(0, 360, 1500)
	add_platform(1440, 220, 640, 40)
	add_platform(2020, 60, 640, 40)
	add_platform(2600, -100, 640, 40)
	add_platform(3180, -300, 2760, 40)
	add_timed_laser(4200, -300)
	add_operation_gate(5280, -300)
	add_platform(5940, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(800, 60), Vector2(2200, -240), Vector2(3600, -600), Vector2(4500, -600)]
	for i in at.size():
		add_sentry("Sentry%02d" % (i + 1), at[i], 90 if i >= 2 else 70)
