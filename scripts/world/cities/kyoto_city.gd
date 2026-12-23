class_name KyotoCity
extends RefCounted
## Kyoto, 2157: the first city outside Los Angeles and Kaito's home. A compact 32 km square of four
## districts, each with two quests, two residents and two landmarks. Place names are real but the
## buildings and people are invented. Fights happen at works and depots, never at temples or shrines.

static var _definition: WorldDefinition = null


## The city as data. Opens as soon as Kaito, the starting operative, is on the squad.
static func definition() -> WorldDefinition:
	if _definition == null:
		var d := WorldDefinition.new(_build_content, CityBuilder.clear_areas)
		d.id = "kyoto"
		d.identity = "kyoto-2157-v1"
		d.display_name = "Kyoto"
		d.map_title = "Kyoto 2157 · 32 × 32 km"
		d.size = 32000
		d.region_columns = 2
		d.region_size = 16000
		d.regions = [
			WorldModels.Region.new(0, "Arashiyama Reserve", "forest"), WorldModels.Region.new(1, "Higashiyama Terraces", "highland"),
			WorldModels.Region.new(2, "Fushimi Foundry Docks", "foundry"), WorldModels.Region.new(3, "Gion Lantern Quarter", "palace")]
		d.stations = CityBuilder.stations()
		d.landmarks = CityBuilder.landmarks(["Togetsu Span", "Bamboo Hush Path", "Higashiyama Funicular", "Maple Terrace", "Fushimi Stacks", "Canal Lock Gardens", "Shijo Light Bridge", "Lantern Lane"])
		d.river = [WorldPoint.new(15000, 0), WorldPoint.new(16500, 12000), WorldPoint.new(15500, 24000), WorldPoint.new(17000, 32000)]
		d.river_half_width = 60.0
		d.urban_region_ids = {2: true, 3: true}
		d.prop_kind = _choose_prop
		d.art_folder = "res://assets/world/kyoto/"
		d.skyport = WorldPoint.new(20000, 20060)
		d.unlock_operative = OperativeRoster.STARTER
		_definition = d
	return _definition


## Picks art by district: Gion townhouses, teahouses and storehouses; Fushimi storehouses, foundries
## and cranes; maple and bamboo in Arashiyama; maple and stone gardens in Higashiyama. Uses high hash
## bits because the low ones already set the prop's position.
static func _choose_prop(region: int, _urban: bool, hash_value: int) -> int:
	var pick := hash_value >> 8
	match region:
		3: return pick % 3
		2: return 2 + pick % 3
		0: return 6 if pick % 2 == 0 else 5
	return 5 if pick % 2 == 0 else 7


## Assembles the city's people, places and activities.
static func _build_content() -> WorldModels.CityContent:
	return WorldModels.CityContent.new(
		_build_quests(),
		_build_residents(),
		[WorldContentModels.InteriorDefinition.new("safehouse_kyoto_gion", "The Kamo Hearth (Gion Safehouse)", "kyoto_gion_hub", WorldPoint.new(20025, 20015), "safehouse", ["rest_heal", "squad_briefing"])],
		{"safehouse_kyoto_gion": true},
		[WorldContentModels.SideOperationDefinition.new("op_kyoto_kamo_locks", "The Kamo Locks", "sabotage", 2, WorldPoint.new(12000, 20060), "res://scenes/gameplay/kyoto_kamo_locks.tscn", 250, 60)],
		_conversations())


## Eight residents, two per district, each moving a short way between day and evening.
static func _build_residents() -> Array:
	return [
        WorldContentModels.NamedResident.new("knpc_hana", "Hana", "Lantern Row Keeper", "Civic Recovery Network", 3, "kyoto_gion_hub", WorldPoint.new(20140, 20110), WorldPoint.new(20110, 20090), "The lanterns here were lit by hand long before anyone wired them.", "dialog_knpc_hana"),
        WorldContentModels.NamedResident.new("knpc_tomo", "Tomo", "Bridge Council Clerk", "Civic Recovery Network", 3, "kyoto_gion_hub", WorldPoint.new(19860, 20110), WorldPoint.new(19890, 20090), "Every argument in Gion ends up on this bridge eventually.", "dialog_knpc_tomo"),
        WorldContentModels.NamedResident.new("knpc_rin", "Rin", "Terrace Archivist", "Free Signal Collective", 1, "kyoto_higashiyama_hub", WorldPoint.new(20120, 11880), WorldPoint.new(20090, 11900), "Paper survives power cuts. That is why they keep burning it.", "dialog_knpc_rin"),
        WorldContentModels.NamedResident.new("knpc_sensei_oda", "Oda", "Retired Sword Instructor", "Independent Couriers", 1, "kyoto_higashiyama_hub", WorldPoint.new(19880, 11700), WorldPoint.new(19910, 11720), "Kaito still stands too far forward. Tell him I said so.", "dialog_knpc_oda"),
        WorldContentModels.NamedResident.new("knpc_goro", "Goro", "Furnace Shift Lead", "Reclamation Guild", 2, "kyoto_fushimi_hub", WorldPoint.new(12120, 20130), WorldPoint.new(12090, 20110), "Cold furnaces mean hungry families. Simple as that.", "dialog_knpc_goro"),
        WorldContentModels.NamedResident.new("knpc_ume", "Ume", "Barge Pilot", "Independent Couriers", 2, "kyoto_fushimi_hub", WorldPoint.new(11860, 20140), WorldPoint.new(11890, 20120), "The canal only looks slow. Ask anyone who has fallen in.", "dialog_knpc_ume"),
        WorldContentModels.NamedResident.new("knpc_yuki", "Yuki", "Reserve Warden", "Reclamation Guild", 0, "kyoto_arashiyama_hub", WorldPoint.new(12120, 11880), WorldPoint.new(12090, 11900), "Listen. The bamboo tells you when someone is walking through it.", "dialog_knpc_yuki"),
        WorldContentModels.NamedResident.new("knpc_kenji", "Kenji", "Seed Bank Courier", "Civic Recovery Network", 0, "kyoto_arashiyama_hub", WorldPoint.new(11860, 11880), WorldPoint.new(11890, 11900), "Every crate I carry is someone's next ten harvests.", "dialog_knpc_kenji")
	]


## Two quests per district. The second of each pair follows the first. Kaito's own story is in Higashiyama.
static func _build_quests() -> Array:
	return [
        QuestModels.QuestDefinition.new("kq_gion_01", "Dark Row", "Restore the power that keeps Gion's lantern row lit and drive off the drones mapping it.", 3, QuestModels.QuestCategory.DISTRICT, 1, "", "",
            [
                QuestModels.QuestObjective.new("kobj_gion01_1", "Speak with Hana on Lantern Row.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(20140, 20110), 14, "knpc_hana"),
                QuestModels.QuestObjective.new("kobj_gion01_2", "Repair the lantern row relay.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(20190, 20140), 12),
                QuestModels.QuestObjective.new("kobj_gion01_3", "Destroy the mapping drones at the depot.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(20340, 20260), 20)
            ], [], QuestModels.QuestReward.new(110, 150)),
        QuestModels.QuestDefinition.new("kq_gion_02", "The Vote on Shijo Bridge", "Help the quarter decide what its one shipment of parts should repair.", 3, QuestModels.QuestCategory.DISTRICT, 1, "kq_gion_01", "",
            [
                QuestModels.QuestObjective.new("kobj_gion02_1", "Meet Tomo at the bridge council.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(19860, 20110), 14, "knpc_tomo"),
                QuestModels.QuestObjective.new("kobj_gion02_2", "Decide where the parts go.", QuestModels.ObjectiveType.MAKE_CONSEQUENTIAL_CHOICE, WorldPoint.new(19820, 20140), 14),
                QuestModels.QuestObjective.new("kobj_gion02_3", "Tell the council your decision.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(19820, 20140), 14)
            ],
            [
                QuestModels.QuestBranchChoice.new("choice_kyoto_pumps", "Repair the River Pumps", "Sends the parts to the Kamo flood pumps.", "The river crews get this shipment. The lantern grid waits.", "service_kyoto_pumps"),
                QuestModels.QuestBranchChoice.new("choice_kyoto_grid", "Repair the Lantern Grid", "Sends the parts to the quarter's power grid.", "The grid crews get this shipment. The pumps wait.", "service_kyoto_grid")
            ], QuestModels.QuestReward.new(180, 260)),
        QuestModels.QuestDefinition.new("kq_higashi_01", "Terrace Records", "Find out who has been copying the terrace archive's records.", 1, QuestModels.QuestCategory.DISTRICT, 1, "", "",
            [
                QuestModels.QuestObjective.new("kobj_higa01_1", "Speak with Rin at the terrace archive.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(20120, 11880), 14, "knpc_rin"),
                QuestModels.QuestObjective.new("kobj_higa01_2", "Examine the tap on the archive line.", QuestModels.ObjectiveType.INVESTIGATE, WorldPoint.new(20170, 11840), 12),
                QuestModels.QuestObjective.new("kobj_higa01_3", "Destroy the relay drones at the funicular yard.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(20340, 11720), 20)
            ], [], QuestModels.QuestReward.new(110, 160)),
        QuestModels.QuestDefinition.new("kq_higashi_02", "Too Far Forward", "Kaito returns to the teacher who trained him.", 1, QuestModels.QuestCategory.OPERATIVE, 1, "kq_higashi_01", OperativeRoster.STARTER,
            [
                QuestModels.QuestObjective.new("kobj_higa02_1", "Visit Oda.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(19880, 11700), 14, "knpc_sensei_oda"),
                QuestModels.QuestObjective.new("kobj_higa02_2", "Recover the training records from the old hall's cellar.", QuestModels.ObjectiveType.INVESTIGATE, WorldPoint.new(19840, 11660), 12),
                QuestModels.QuestObjective.new("kobj_higa02_3", "Stop the salvage drones at the cable station.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(19700, 11540), 20)
            ], [], QuestModels.QuestReward.new(200, 200)),
        QuestModels.QuestDefinition.new("kq_fushimi_01", "Cold Furnaces", "Get a stalled foundry shift running again.", 2, QuestModels.QuestCategory.DISTRICT, 1, "", "",
            [
                QuestModels.QuestObjective.new("kobj_fush01_1", "Speak with Goro at the foundry gate.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(12120, 20130), 14, "knpc_goro"),
                QuestModels.QuestObjective.new("kobj_fush01_2", "Repair the furnace feed line.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(12170, 20170), 12),
                QuestModels.QuestObjective.new("kobj_fush01_3", "Clear the enforcer drones from the coal yard.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(12330, 20280), 20)
            ], [], QuestModels.QuestReward.new(120, 170)),
        QuestModels.QuestDefinition.new("kq_fushimi_02", "The Barge Line", "Move a cargo of medicine past the blockade on the canal.", 2, QuestModels.QuestCategory.DISTRICT, 1, "kq_fushimi_01", "",
            [
                QuestModels.QuestObjective.new("kobj_fush02_1", "Meet Ume at the canal steps.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(11860, 20140), 14, "knpc_ume"),
                QuestModels.QuestObjective.new("kobj_fush02_2", "Deliver the medicine to the lock keeper's shed.", QuestModels.ObjectiveType.DELIVER_PAYLOAD, WorldPoint.new(11780, 20220), 12),
                QuestModels.QuestObjective.new("kobj_fush02_3", "Break the drone blockade at the barge pens.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(11660, 20330), 20)
            ], [], QuestModels.QuestReward.new(160, 240)),
        QuestModels.QuestDefinition.new("kq_arashi_01", "Listening Post", "Find out why the reserve's sensor line has gone quiet.", 0, QuestModels.QuestCategory.DISTRICT, 1, "", "",
            [
                QuestModels.QuestObjective.new("kobj_aras01_1", "Speak with Yuki at the warden's hut.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(12120, 11880), 14, "knpc_yuki"),
                QuestModels.QuestObjective.new("kobj_aras01_2", "Repair the buried sensor line.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(12170, 11830), 12),
                QuestModels.QuestObjective.new("kobj_aras01_3", "Destroy the drones jamming the reserve.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(12340, 11710), 20)
            ], [], QuestModels.QuestReward.new(110, 150)),
        QuestModels.QuestDefinition.new("kq_arashi_02", "Seed Road", "See a seed bank shipment safely out of the reserve.", 0, QuestModels.QuestCategory.DISTRICT, 1, "kq_arashi_01", "",
            [
                QuestModels.QuestObjective.new("kobj_aras02_1", "Meet Kenji at the road head.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(11860, 11880), 14, "knpc_kenji"),
                QuestModels.QuestObjective.new("kobj_aras02_2", "Carry the seed crate to the ford.", QuestModels.ObjectiveType.DELIVER_PAYLOAD, WorldPoint.new(11780, 11800), 12),
                QuestModels.QuestObjective.new("kobj_aras02_3", "Drive off the drones raiding the ford road.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(11660, 11680), 20)
            ], [], QuestModels.QuestReward.new(160, 230))
	]


## Written conversations. Combat objectives have none. Not voiced, and shown in English until translated.
static func _conversations() -> Dictionary:
	return {

        		"kobj_gion01_1": WorldDialogueCatalog.Conversation.new("Hana", ["Half the row went dark at dusk. The relay behind the tea stalls has been cut, not worn through.", "Mend it, please. Then look at the depot; something up there has been mapping every door on this street."]),
        		"kobj_gion01_2": WorldDialogueCatalog.Conversation.new("Field Note", ["The cut ends splice cleanly. Lanterns come back along the row, one house at a time."]),
        		"kobj_gion02_1": WorldDialogueCatalog.Conversation.new("Tomo", ["One shipment of parts came through. The council has argued for three nights and got nowhere.", "They asked for someone from outside the quarter to decide. Kaito's people will do."]),
        		"kobj_gion02_2": WorldDialogueCatalog.Conversation.new("Bridge Council", ["The pumps or the grid. Whichever you name, the other waits until spring."]),
        		"kobj_gion02_3": WorldDialogueCatalog.Conversation.new("Bridge Council", ["It is written down. The crews will start in the morning."]),
        		"kobj_higa01_1": WorldDialogueCatalog.Conversation.new("Rin", ["Somebody is reading our catalogue as fast as we write it. Birth rolls, land records, all of it.", "There is a tap on the line somewhere near the east wall. Find it for me."]),
        		"kobj_higa01_2": WorldDialogueCatalog.Conversation.new("Field Note", ["The tap is recent and neat. Its signal runs uphill, toward the old funicular yard."]),
        		"kobj_higa02_1": WorldDialogueCatalog.Conversation.new("Oda", ["You still stand too far forward, Kaito. You did at twelve, too.", "Your first training records are in the old hall's cellar. Salvagers have been sniffing around. Fetch them before they do."]),
        		"kobj_higa02_2": WorldDialogueCatalog.Conversation.new("Kaito", ["Every drill, in his handwriting. He marked the same mistake forty times."]),
        		"kobj_fush01_1": WorldDialogueCatalog.Conversation.new("Goro", ["No feed, no heat. No heat, no shift. And there are two hundred people on this shift.", "The feed line is split near the east wall. Once it holds, those drones in the coal yard will come looking."]),
        		"kobj_fush01_2": WorldDialogueCatalog.Conversation.new("Field Note", ["The line takes pressure. Somewhere behind the wall, the first furnace catches with a low thump."]),
        		"kobj_fush02_1": WorldDialogueCatalog.Conversation.new("Ume", ["The blockade checks every hull. It does not check a person walking the towpath with a crate.", "Get this to the lock keeper. I will draw their eyes down the canal."]),
        		"kobj_fush02_2": WorldDialogueCatalog.Conversation.new("Field Note", ["The keeper signs for the medicine and points at the barge pens without saying a word."]),
        		"kobj_aras01_1": WorldDialogueCatalog.Conversation.new("Yuki", ["The sensor line stopped reporting at noon. Nothing in the reserve goes quiet by accident.", "The break should be just past the hut. Be careful what you step on."]),
        		"kobj_aras01_2": WorldDialogueCatalog.Conversation.new("Field Note", ["The line wakes up, and at once reports a jamming source to the northeast."]),
        		"kobj_aras02_1": WorldDialogueCatalog.Conversation.new("Kenji", ["Forty years of seed stock in one crate. I would rather not be the man who dropped it.", "Help me get it to the ford. They have been raiding that road all month."]),
        		"kobj_aras02_2": WorldDialogueCatalog.Conversation.new("Field Note", ["The crate is handed across at the ford. Then a shape moves between the trees on the road behind you."]),
	}
