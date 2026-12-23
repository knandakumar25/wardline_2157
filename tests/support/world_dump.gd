class_name WorldDump
extends RefCounted
## Test helper: builds a stable text description of every city's geography, authored content, written
## dialogue and sampled generated chunks, plus the Los Angeles catalogs. Its SHA-256 was recorded from the
## C# implementation (2026-12-20) so the GDScript data can be proven identical.

## Formats a number the way C# prints it: whole numbers without a decimal point.
static func n(v) -> String:
	var f := float(v)
	return str(int(f)) if f == floor(f) else str(f)

## Formats a point as x,y,layer with one decimal.
static func P(p: WorldPoint) -> String:
	return "%.1f,%.1f,%d" % [p.x, p.y, p.layer]

## Turns an enum key such as DEFEAT_HOSTILES into DefeatHostiles.
static func pascal(key: String) -> String:
	var out := ""
	for part in key.to_lower().split("_"):
		out += part.capitalize()
	return out

## Upper-case hex of a byte array.
static func hexs(bytes: PackedByteArray) -> String:
	return bytes.hex_encode().to_upper()

## Returns the description text (newline separated, ending with a newline).
static func describe() -> String:
	var t := PackedStringArray()
	for c: WorldDefinition in CityRegistry.all():
		var urb := c.urban_region_ids.keys()
		urb.sort()
		t.append("CITY %s|%s|%s|%s|%d|%d|%d|%s|%s|%s|%s|%s|%s|%s|%s|%s" % [c.id, c.identity, c.display_name, c.map_title, c.size, c.region_columns, c.region_size,
			P(c.skyport), c.unlock_operative, ("" if c.unlock_after_mission == 0 else str(c.unlock_after_mission)), n(c.river_half_width),
			("" if not c.has_coast() else n(c.coast_start_x)), ("" if c.rail_y < 0 else n(c.rail_y)), ",".join(c.layer_names),
			",".join(PackedStringArray(urb.map(func(x): return str(x)))), c.art_folder])
		for r: WorldModels.Region in c.regions: t.append("R%d|%s|%s" % [r.id, r.name, r.biome])
		for s: WorldModels.Station in c.stations: t.append("S%d|%s" % [s.id, P(s.position)])
		for e: WorldModels.Entrance in c.entrances: t.append("E%d|%s" % [e.mission, P(e.position)])
		for l: WorldModels.Landmark in c.landmarks: t.append("L%d|%s|%s|%s" % [l.id, l.name, l.kind, P(l.position)])
		for e: WorldPoint in c.elevators: t.append("V" + P(e))
		for e: WorldPoint in c.river: t.append("W" + P(e))
		for e: WorldModels.SeaEdge in c.sea_edges: t.append("SEA%s|%s" % [pascal(WorldModels.SeaSide.keys()[e.side]), n(e.depth)])
		for e: WorldModels.LakeFootprint in c.lakes: t.append("LAKE%d|%s|%s|%s|%s" % [e.region_id, n(e.center_x), n(e.center_y), n(e.radius_x), n(e.radius_y)])
		var content := c.content()
		for r: WorldContentModels.NamedResident in content.residents:
			t.append("N%s|%s|%s|%s|%d|%s|%s|%s|%s|%s" % [r.id, r.name, r.title, r.faction, r.region_id, r.home_pocket_id, P(r.day_location), P(r.evening_location), r.greeting_dialogue, r.dialog_graph_id])
		for i: WorldContentModels.InteriorDefinition in content.interiors:
			t.append("I%s|%s|%s|%s|%s|%s" % [i.id, i.name, i.pocket_id, P(i.entrance_location), i.interior_kind, ",".join(PackedStringArray(i.provided_services))])
		for o: WorldContentModels.SideOperationDefinition in content.operations:
			t.append("O%s|%s|%s|%d|%s|%s|%d|%d" % [o.id, o.name, o.operation_family, o.region_id, P(o.terminal_location), o.scene_path, o.first_clear_sparks, o.repeat_credits])
		var safes := content.listed_safehouse_ids.keys()
		safes.sort()
		t.append("SAFE " + ",".join(PackedStringArray(safes)))
		for q: QuestModels.QuestDefinition in content.quests:
			t.append("Q%s|%s|%s|%d|%s|%d|%s|%s|%s" % [q.id, q.title, q.summary, q.region_id, pascal(QuestModels.QuestCategory.keys()[q.category]), q.min_campaign_mission, q.prerequisite_quest_id, q.required_operative, _reward(q.reward)])
			for o: QuestModels.QuestObjective in q.objectives:
				var talk := WorldDialogueCatalog.for_objective(o)
				t.append("  OB%s|%s|%s|%s|%s|%s|%d|%s|%s" % [o.id, o.description, pascal(QuestModels.ObjectiveType.keys()[o.type]), P(o.target_location), n(o.interaction_radius), o.target_entity_id, o.required_count, talk.speaker, "/".join(PackedStringArray(talk.lines))])
			for b: QuestModels.QuestBranchChoice in q.branch_choices:
				t.append("  CH%s|%s|%s|%s|%s" % [b.choice_id, b.title, b.description, b.consequence_summary, b.unlocked_service_id])
		var clear := c.clear_areas()
		t.append("CLEAR %d %s" % [clear.size(), ";".join(PackedStringArray(clear.map(func(p): return P(p))))])
		for x in range(0, 250, 37):
			for y in range(0, 250, 37):
				var chunk := WorldGeneration.generate(Vector3i(x, y, 0), c)
				t.append("C%d,%d|%s" % [x, y, hexs(chunk.terrain)])
				for p: WorldGeneration.WorldProp in chunk.props:
					t.append("P%s|%s|%s|%s|%d|%s" % [n(p.x), n(p.y), n(p.width), n(p.depth), p.kind, "True" if p.solid else "False"])
	for a in [Vector3i(0, 0, 0), Vector3i(999, 999, 0), Vector3i(375, 125, 0), Vector3i(343, 343, 0), Vector3i(250, 250, 0), Vector3i(343, 593, 0), Vector3i(468, 500, 0), Vector3i(600, 843, 0), Vector3i(990, 400, 0), Vector3i(500, 843, 0), Vector3i(343, 345, 1), Vector3i(593, 843, 2)]:
		var chunk := WorldGeneration.generate(a)
		t.append("LAC%d,%d,%d|%s" % [a.x, a.y, a.z, hexs(chunk.terrain)])
		for p: WorldGeneration.WorldProp in chunk.props:
			t.append("P%s|%s|%s|%s|%d|%s" % [n(p.x), n(p.y), n(p.width), n(p.depth), p.kind, "True" if p.solid else "False"])
	for v: WorldContentModels.VehicleDefinition in WorldContentCatalog.vehicles():
		t.append("VEH%s|%s|%s|%s|%s|%s|%d" % [v.id, v.name, n(v.max_speed_metres_per_sec), n(v.acceleration), n(v.handling), "True" if v.can_enter_water else "False", v.unlock_cost_credits])
	for p: WorldContentModels.ActivityPocket in WorldContentCatalog.pockets():
		t.append("POCKET%s|%s|%d|%s|%s|%s|%s|%s|%s" % [p.id, p.name, p.region_id, P(p.center), n(p.radius_metres), "True" if p.is_safe_zone else "False", ",".join(PackedStringArray(p.resident_ids)), ",".join(PackedStringArray(p.interior_ids)), ",".join(PackedStringArray(p.activity_ids))])
	for c: WorldContentModels.RegionalChallenge in WorldContentCatalog.challenges():
		t.append("CHAL%s|%s|%d|%s|%s|%s|%s|%d|%d" % [c.id, c.name, c.region_id, pascal(WorldContentModels.ChallengeType.keys()[c.type]), P(c.start_location), n(c.gold_time_seconds), n(c.silver_time_seconds), c.first_clear_sparks, c.repeat_credits])
	for o: WorldContentModels.SideOperationDefinition in WorldContentCatalog.side_operations():
		t.append("SIDE%s|%s|%s|%d|%s|%s|%d|%d" % [o.id, o.name, o.operation_family, o.region_id, P(o.terminal_location), o.scene_path, o.first_clear_sparks, o.repeat_credits])
	for q: QuestModels.QuestDefinition in WorldContentCatalog.quests():
		var objs := PackedStringArray()
		for o: QuestModels.QuestObjective in q.objectives:
			objs.append("%s/%s/%s/%s/%s/%s/%d" % [o.id, o.description, pascal(QuestModels.ObjectiveType.keys()[o.type]), P(o.target_location), n(o.interaction_radius), o.target_entity_id, o.required_count])
		var chs := PackedStringArray()
		for b: QuestModels.QuestBranchChoice in q.branch_choices:
			chs.append("%s/%s/%s/%s/%s" % [b.choice_id, b.title, b.description, b.consequence_summary, b.unlocked_service_id])
		t.append("ALLQ%s|%s|%s|%d|%s|%d|%s|%s|%s|%s|%s" % [q.id, q.title, q.summary, q.region_id, pascal(QuestModels.QuestCategory.keys()[q.category]), q.min_campaign_mission, q.prerequisite_quest_id, q.required_operative, _reward(q.reward), ";".join(objs), ";".join(chs)])
	return "\n".join(t) + "\n"

## Formats a quest reward.
static func _reward(r: QuestModels.QuestReward) -> String:
	return "%d,%d,%s,%s,%s,%d" % [r.hero_sparks, r.city_credits, r.bonus_module_id, r.bonus_gadget_id, r.faction_id, r.faction_reputation]
