class_name MumbaiViaductGridMission
extends BeaconOperationMission
## City operation "MumbaiViaductGrid": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "op_mumbai"

func city_operation_title() -> String:
	return "The Viaduct Grid"

func skyline_palette() -> SkylineBackdrop.Palette:
	return SkylineBackdrop.Palette.NEON_RUST

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6100, 2120)

func start_position() -> Vector2:
	return Vector2(200, 600 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(5000, 240)

func exit_position() -> Vector2:
	return Vector2(5750, 240)

func approach_objective() -> String:
	return "Cross the broken viaducts"

func beacon_objective() -> String:
	return "Destroy the grid beacon"

func beacon_zone_x() -> float:
	return 3900

func completion_line() -> String:
	return "OPERATION COMPLETE  /  THE VIADUCT GRID"

func intro_line() -> String:
	return "AXIOM-7: The occupation is draining Mumbai's solar grid through the viaducts. Break the beacon."

func shrines() -> Array:
	return [{"name": "CheckpointSpan", "position": Vector2(2500, 360)}, {"name": "CheckpointDeck", "position": Vector2(4000, 240)}]

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(-100, 600, 1000)
	ground(1060, 600, 300)
	ground(1360, 480, 320)
	ground(1680, 360, 420)
	ground(2280, 360, 560)
	add_timed_laser(2660, 360)
	add_mover("ViaductSpan", Vector2(2880, 360), Vector2(240, 0), 5.5)
	ground(3320, 360, 360)
	ground(3680, 240, 2300)
	add_operation_gate(5400, 240)
	add_platform(5980, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func build_hazards() -> void:
	add_surge(3500, 360, 120)

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(1200, 330), Vector2(2400, 90), Vector2(3480, 90), Vector2(4300, -40), Vector2(4800, -60), Vector2(5200, -70)]
	for i in at.size():
		add_sentry("GridSentry%02d" % (i + 1), at[i], 90 if i >= 3 else 70)
