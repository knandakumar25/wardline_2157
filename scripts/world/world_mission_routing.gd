class_name WorldMissionRouting
extends RefCounted
## Single launch catalog preserves mission-owned arrivals and the existing Act II/III introduction chain.


## Returns the story entry scene. Act III end/start screens themselves continue into the Stratos Docks intro.
static func launch_path(mission: int) -> String:
	match mission:
		5: return "res://scenes/cutscenes/act_ii_opening.tscn"
		6: return "res://scenes/cutscenes/cyber_grave_intro.tscn"
		7: return "res://scenes/cutscenes/foundry_forge_intro.tscn"
		8: return "res://scenes/ui/act_ii_end_screen.tscn"
		9: return "res://scenes/cutscenes/spire_outer_hull_intro.tscn"
		10: return "res://scenes/cutscenes/cyber_nexus_intro.tscn"
		11: return "res://scenes/cutscenes/apex_bastion_intro.tscn"
		12: return "res://scenes/cutscenes/judgment_day_intro.tscn"
	return LevelCatalog.scene_path(mission)
