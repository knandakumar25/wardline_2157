class_name HonoluluPumpingStationMission
extends BeaconOperationMission
## City operation "HonoluluPumpingStation": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "op_honolulu"

func city_operation_title() -> String:
	return "The Pumping Station"

func skyline_palette() -> SkylineBackdrop.Palette:
	return SkylineBackdrop.Palette.DAWN

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 5900, 2120)

func start_position() -> Vector2:
	return Vector2(200, 120 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4700, 600)

func exit_position() -> Vector2:
	return Vector2(5500, 600)

func approach_objective() -> String:
	return "Descend through the pump tiers"

func beacon_objective() -> String:
	return "Destroy the pump control beacon"

func beacon_zone_x() -> float:
	return 3600

func completion_line() -> String:
	return "OPERATION COMPLETE  /  THE PUMPING STATION"

func intro_line() -> String:
	return "AXIOM-7: They've locked the pumps, and the rains are coming. Get down to the control floor."

func shrines() -> Array:
	return [{"name": "CheckpointTier", "position": Vector2(2050, 360)}, {"name": "CheckpointFloor", "position": Vector2(3700, 600)}]

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(-100, 120, 900)
	ground(960, 240, 460)
	add_mover("PumpFerryUpper", Vector2(1460, 240), Vector2(240, 0), 5)
	ground(1900, 360, 700)
	add_timed_laser(2300, 360)
	ground(2760, 480, 400)
	add_mover("PumpFerryLower", Vector2(3200, 480), Vector2(180, 0), 4.5)
	ground(3580, 600, 2200)
	add_operation_gate(5100, 600)
	add_platform(5780, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func build_hazards() -> void:
	add_surge(4100, 600, 160)

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(1100, -30), Vector2(1980, 90), Vector2(2900, 210), Vector2(3800, 330), Vector2(4400, 320), Vector2(4900, 310)]
	for i in at.size():
		add_sentry("PumpSentry%02d" % (i + 1), at[i], 90 if i >= 3 else 70)
