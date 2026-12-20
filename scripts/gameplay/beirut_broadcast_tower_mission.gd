class_name BeirutBroadcastTowerMission
extends BeaconOperationMission
## City operation "BeirutBroadcastTower": a BeaconOperationMission with its own geometry, hazards and sentries.
## Converted from the C# class of the same name by tools/convert/city_missions.py.

func operation_id() -> String:
	return "op_beirut"

func city_operation_title() -> String:
	return "The Broadcast Tower"

func skyline_palette() -> SkylineBackdrop.Palette:
	return SkylineBackdrop.Palette.DUSK

func world_bounds() -> Rect2i:
	return Rect2i(0, -1300, 5400, 2120)

func start_position() -> Vector2:
	return Vector2(200, 600 - FEET_OFFSET)

func beacon_position() -> Vector2:
	return Vector2(4300, -360)

func exit_position() -> Vector2:
	return Vector2(5050, -360)

func approach_objective() -> String:
	return "Climb the broadcast tower"

func beacon_objective() -> String:
	return "Destroy the jamming beacon"

func beacon_zone_x() -> float:
	return 3100

func completion_line() -> String:
	return "OPERATION COMPLETE  /  THE BROADCAST TOWER"

func intro_line() -> String:
	return "AXIOM-7: This tower is jamming every free station in the city. Take out its beacon and we get the airwaves back."

func shrines() -> Array:
	return [{"name": "CheckpointBase", "position": Vector2(1500, 600)}, {"name": "CheckpointDeck", "position": Vector2(3200, -360)}]

func build_geometry() -> void:
	add_platform(-160, world_bounds().position.y, 160, 2400, PalacePlatform.Surface.WALL)
	ground(-100, 600, 2200)
	add_timed_laser(1050, 600)
	# The shaft's walls stop short of its floor, so the player walks in from the west.
	add_platform(2100, -1300, 90, 1700, PalacePlatform.Surface.WALL, false, "ShaftWestWall")
	add_platform(2430, -240, 90, 1640, PalacePlatform.Surface.WALL, false, "ShaftEastWall")
	ground(2100, 600, 420)
	var ledges: Array[float] = [480.0, 360.0, 240.0, 120.0, 0.0, -120.0, -240.0, -360.0]
	for i in ledges.size():
		add_platform(2300 if i % 2 == 0 else 2190, ledges[i], 130, 22, PalacePlatform.Surface.WOOD, true, "ShaftLedge%d" % (i + 1))
	ground(2520, -360, 2800)
	add_operation_gate(4700, -360)
	add_platform(5320, world_bounds().position.y, 100, 2600, PalacePlatform.Surface.WALL, false, "EastWall")

func build_hazards() -> void:
	add_surge(3700, -360, 140)

func spawn_enemies() -> void:
	var at: Array[Vector2] = [Vector2(700, 330), Vector2(1600, 330), Vector2(2850, -630), Vector2(3500, -630), Vector2(4100, -640), Vector2(4500, -650)]
	for i in at.size():
		add_sentry("TowerSentry%02d" % (i + 1), at[i], 90 if i >= 3 else 70)
