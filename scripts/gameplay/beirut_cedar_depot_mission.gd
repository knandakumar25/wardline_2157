class_name BeirutCedarDepotMission
extends BeaconOperationMission
## City operation "BeirutCedarDepot": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "op_beirut_2"

func city_operation_title() -> String:
	return "The Cedar Depot"

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6000, 2120)

func start_position() -> Vector2:
	return Vector2(220, 340 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4800, -60)

func exit_position() -> Vector2:
	return Vector2(5650, -60)

func approach_objective() -> String:
	return "Cross the cedar depot"

func beacon_objective() -> String:
	return "Destroy the depot's control beacon"

func beacon_zone_x() -> float:
	return 3700

func completion_line() -> String:
	return "OPERATION COMPLETE  /  THE CEDAR DEPOT"

func intro_line() -> String:
	return "AXIOM-7: They are hiding stolen supplies in this depot. Work through the yard and cut the control beacon."

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(0, 340, 1900)
	add_platform(1840, 200, 760, 40)
	add_platform(2540, 60, 760, 40)
	add_platform(3240, -60, 2700, 40)
	add_operation_gate(5280, -60)
	add_platform(5940, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(1000, 40), Vector2(2200, -100), Vector2(3700, -360), Vector2(4400, -360)]
	for i in at.size():
		add_sentry("Sentry%02d" % (i + 1), at[i], 90 if i >= 2 else 70)
