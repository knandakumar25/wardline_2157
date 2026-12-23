class_name DubaiSaltPlantMission
extends BeaconOperationMission
## City operation "DubaiSaltPlant": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "op_dubai"

func city_operation_title() -> String:
	return "The Salt Plant"

func skyline_palette() -> SkylineBackdrop.Palette:
	return SkylineBackdrop.Palette.CITADEL

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6000, 2120)

func start_position() -> Vector2:
	return Vector2(200, 600 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4900, -240)

func exit_position() -> Vector2:
	return Vector2(5650, -240)

func approach_objective() -> String:
	return "Climb the desalination plant"

func beacon_objective() -> String:
	return "Destroy the plant's control beacon"

func beacon_zone_x() -> float:
	return 3800

func completion_line() -> String:
	return "OPERATION COMPLETE  /  THE SALT PLANT"

func intro_line() -> String:
	return "AXIOM-7: This plant is rationing the city's water. Get onto the roof and cut the control beacon."

func shrines() -> Array:
	return [{"name": "CheckpointTank", "position": Vector2(2200, 240)}, {"name": "CheckpointRoof", "position": Vector2(3900, -240)}]

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(-100, 600, 900)
	ground(800, 480, 320)
	ground(1120, 360, 380)
	ground(1680, 360, 200)
	ground(1880, 240, 720)
	add_timed_laser(2400, 240)
	ground(2600, 120, 300)
	ground(2900, 0, 340)
	add_mover("PlantLift", Vector2(3280, 0), Vector2(180, 0), 4.5)
	ground(3640, -120, 200)
	ground(3840, -240, 2100)
	add_operation_gate(5300, -240)
	add_platform(5940, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func build_hazards() -> void:
	add_surge(3080, 0, 120)

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(1250, 90), Vector2(2100, -30), Vector2(3000, -270), Vector2(4200, -510), Vector2(4700, -520), Vector2(5100, -530)]
	for i in at.size():
		add_sentry("PlantSentry%02d" % (i + 1), at[i], 90 if i >= 3 else 70)
