class_name LuandaPowerStationMission
extends BeaconOperationMission
## City operation "LuandaPowerStation": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "op_luanda"

func city_operation_title() -> String:
	return "The Power Station"

func skyline_palette() -> SkylineBackdrop.Palette:
	return SkylineBackdrop.Palette.WILDFIRE

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6100, 2120)

func start_position() -> Vector2:
	return Vector2(200, 600 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(5050, 480)

func exit_position() -> Vector2:
	return Vector2(5800, 480)

func approach_objective() -> String:
	return "Cross the container stacks"

func beacon_objective() -> String:
	return "Destroy the station's control beacon"

func beacon_zone_x() -> float:
	return 4100

func completion_line() -> String:
	return "OPERATION COMPLETE  /  THE POWER STATION"

func intro_line() -> String:
	return "AXIOM-7: Luanda's lights are going to the occupation's port. Shut down the station's control beacon."

func shrines() -> Array:
	return [{"name": "CheckpointStacks", "position": Vector2(2300, 360)}, {"name": "CheckpointHall", "position": Vector2(4350, 480)}]

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(-100, 600, 900)
	var x := 960.0
	var tops: Array[float] = [480.0, 600.0, 480.0, 360.0, 480.0, 600.0, 480.0]
	for top in tops:
		ground(x, top, 280, PalacePlatform.Surface.WOOD)
		x += 280 + 130
	add_mover("CraneLoad", Vector2(x, 480), Vector2(200, 0), 5)
	ground(x + 420, 480, 6020 - (x + 420))
	add_operation_gate(5500, 480)
	add_platform(6020, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func build_hazards() -> void:
	add_surge(4500, 480, 140)
	add_surge(4800, 480, 100)

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(1100, 210), Vector2(1900, 90), Vector2(2700, 90), Vector2(4200, 210), Vector2(4700, 200), Vector2(5200, 190)]
	for i in at.size():
		add_sentry("StationSentry%02d" % (i + 1), at[i], 90 if i >= 3 else 70)
