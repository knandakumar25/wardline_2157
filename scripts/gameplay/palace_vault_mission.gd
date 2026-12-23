class_name PalaceVaultMission
extends BeaconOperationMission
## City operation "PalaceVault": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "side_op_palace_vault"

func city_operation_title() -> String:
	return "Palace Vault Reclamation"

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 6000, 2120)

func start_position() -> Vector2:
	return Vector2(220, 200 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4750, -180)

func exit_position() -> Vector2:
	return Vector2(5650, -180)

func approach_objective() -> String:
	return "Descend into the vault"

func beacon_objective() -> String:
	return "Destroy the vault's control beacon"

func beacon_zone_x() -> float:
	return 3600

func completion_line() -> String:
	return "OPERATION COMPLETE  /  PALACE VAULT RECLAMATION"

func intro_line() -> String:
	return "AXIOM-7: The vault holds what they took from the old palace. Work through the galleries and cut the control beacon."

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(0, 200, 1400)
	add_platform(1340, 120, 700, 40, PalacePlatform.Surface.WALL)
	add_platform(2000, 40, 800, 40)
	add_platform(2760, -60, 700, 40)
	add_platform(3420, -180, 2520, 40)
	add_operation_gate(5280, -180)
	add_platform(5940, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(800, -100), Vector2(2300, -260), Vector2(3800, -480), Vector2(4400, -480)]
	for i in at.size():
		add_sentry("Sentry%02d" % (i + 1), at[i], 90 if i >= 2 else 70)
