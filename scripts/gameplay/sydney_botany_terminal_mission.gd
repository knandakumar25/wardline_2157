class_name SydneyBotanyTerminalMission
extends BeaconOperationMission
## City operation "SydneyBotanyTerminal": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "op_sydney"

func city_operation_title() -> String:
	return "The Botany Terminal"

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6000, 2120)

func start_position() -> Vector2:
	return Vector2(220, 360 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4900, -120)

func exit_position() -> Vector2:
	return Vector2(5650, -120)

func approach_objective() -> String:
	return "Cross the container terminal"

func beacon_objective() -> String:
	return "Destroy the terminal's control beacon"

func beacon_zone_x() -> float:
	return 3600

func completion_line() -> String:
	return "OPERATION COMPLETE  /  THE BOTANY TERMINAL"

func intro_line() -> String:
	return "AXIOM-7: Every drone cradle in the city ships through this terminal. Get onto the gantry and cut the control beacon."

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(0, 360, 2200)
	add_platform(2140, 260, 800, 40)
	add_platform(2860, 100, 900, 40)
	add_platform(3680, -80, 2260, 40)
	add_operation_gate(5280, -80)
	add_platform(5940, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(1100, 60), Vector2(2500, -40), Vector2(3900, -380), Vector2(4500, -380)]
	for i in at.size():
		add_sentry("Sentry%02d" % (i + 1), at[i], 90 if i >= 2 else 70)
