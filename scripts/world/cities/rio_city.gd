class_name RioCity
extends RefCounted
## Rio de Janeiro, 2157: a post-campaign city with no home operative. Place names are real; the buildings, people and events are invented, and no real institution appears. Fights happen at works, yards and masts only.

const SURF := "Beach Radio Collective"
const RANGERS := "Forest Rangers"
const DOCKERS := "Port Workers' Union"
const GRID := "Hillside Grid Cooperative"
static var _definition: WorldDefinition = null


## The city as data, built on first use.
static func definition() -> WorldDefinition:
	if _definition == null:
		_definition = CityBuilder.build(CityBuilder.CitySpec.new(
        "rio", "rio", "Rio de Janeiro", null,
        [
            CityBuilder.DistrictSpec.new("Favela Heights", "highland", true, [ 0, 1, 2 ], "Cable Car Terrace", "Sugarloaf Lookout"),
            CityBuilder.DistrictSpec.new("Guanabara Port", "foundry", true, [ 2, 3, 4 ], "Container Crane Row", "Fishing Pier"),
            CityBuilder.DistrictSpec.new("Tijuca Forest", "forest", false, [ 5, 6, 7 ], "Relay Canopy", "Waterfall Trail"),
            CityBuilder.DistrictSpec.new("Copacabana Strip", "coast", true, [ 0, 1, 2 ], "Broadcast Mast", "Wave Wall")
        ],
        [
            CityBuilder.PersonSpec.new("dona_lucia", "Lucia", "Grid Keeper", GRID, "Every house on this hill pays in favours, and the favours keep the lights on."),
            CityBuilder.PersonSpec.new("tiago", "Tiago", "Cable Car Mechanic", GRID, "The cars run when I say. The occupation says otherwise. I ignore them."),
            CityBuilder.PersonSpec.new("marcos", "Marcos", "Stevedore Leader", DOCKERS, "They count boxes. We count who is missing from the shift."),
            CityBuilder.PersonSpec.new("ines", "Ines", "Harbour Pilot", DOCKERS, "Fog comes in from the bay and the drones can't see. I can."),
            CityBuilder.PersonSpec.new("raul", "Raul", "Forest Ranger", RANGERS, "Something is humming in the canopy that is not a bird."),
            CityBuilder.PersonSpec.new("beatriz", "Beatriz", "Seed Keeper", RANGERS, "I keep the old seeds in a tin. The machines would not know what to do with them."),
            CityBuilder.PersonSpec.new("caio", "Caio", "Radio Host", SURF, "I read the tides and the troop movements. People listen to both."),
            CityBuilder.PersonSpec.new("marina", "Marina", "Lifeguard", SURF, "Nobody swims after dark now, so I watch the wall instead.")
        ],
        [
            CityBuilder.QuestSpec.new(0, 0, "Dark Terraces", "Bring back the power to the hillside terraces.", CityBuilder.QuestShape.REPAIR,
                "Speak with Lucia at the terrace.", [ "The terraces went dark at the same minute last night.", "Reset the junction box on the stairs and they will answer again." ],
                "Reset the terrace junction box.", "Field Note", [ "One window, then a hundred, flicker back on up the hill." ],
                "Destroy the drones on the stairs."),
            CityBuilder.QuestSpec.new(0, 1, "Silent Cars", "Find why the cable cars stopped on the upper line.", CityBuilder.QuestShape.INVESTIGATE,
                "Meet Tiago at the cable terminal.", [ "Cars two and five are stuck over the drop. Nothing wrong with the cable.", "Look at the drive room. Quietly." ],
                "Inspect the drive room.", "Field Note", [ "A foreign controller is clamped to the drive. It was fitted by someone with a key." ],
                "Clear the guard drones around the terminal."),
            CityBuilder.QuestSpec.new(1, 0, "Wrong Manifest", "Check a container the port says is empty.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Marcos at crane row.", [ "The paper says empty and the crane says forty tonnes.", "Open it before the inspectors arrive." ],
                "Inspect the container.", "Field Note", [ "Stacked inside are sealed ration crates stamped for a place that does not exist." ],
                "Destroy the drones in the container yard."),
            CityBuilder.QuestSpec.new(1, 1, "Fog Run", "Carry a pilot's chart across the bay in the fog.", CityBuilder.QuestShape.DELIVER,
                "Meet Ines at the pier.", [ "The harbour channel moved after the last storm and the official charts are wrong.", "Take mine to the far quay. Do not stop for anyone." ],
                "Carry the chart to the far quay.", "Field Note", [ "The chart is handed over. Behind you, a patrol drone turns its light on the water." ],
                "Drive off the patrol drones at the quay."),
            CityBuilder.QuestSpec.new(2, 0, "The Humming Tree", "Find the source of a hum in the canopy.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Raul at the ranger post.", [ "It started on the third night and it never stops.", "Climb to the relay. I will cover you." ],
                "Examine the relay in the canopy.", "Field Note", [ "A broadcast relay is strapped to the trunk, tuned to wake every dormant drone in the forest." ],
                "Destroy the drones around the relay."),
            CityBuilder.QuestSpec.new(2, 1, "Seed Tin", "Move the last seed store to safety.", CityBuilder.QuestShape.DELIVER,
                "Visit Beatriz at the nursery.", [ "They would burn it for being unlisted. It is only seeds.", "Take the tin down the waterfall trail to the research hut." ],
                "Carry the seed tin to the hut.", "Field Note", [ "The tin is shut inside a sealed cabinet. Something heavy is following along the trail." ],
                "Stop the hunter drones on the trail."),
            CityBuilder.QuestSpec.new(3, 0, "Dead Air", "Restore the beach radio mast.", CityBuilder.QuestShape.REPAIR,
                "Speak with Caio at the studio.", [ "The mast went quiet and half the strip thinks the war is over.", "Reconnect the feed at the base of the mast." ],
                "Reconnect the mast feed.", "Field Note", [ "The first thing the mast carries is a song, and then every voice on the strip." ],
                "Destroy the jammer drones at the mast."),
            CityBuilder.QuestSpec.new(3, 1, "Wave Wall Watch", "Find who has been tampering with the sea wall gates.", CityBuilder.QuestShape.INVESTIGATE,
                "Meet Marina at the lifeguard tower.", [ "The gates open at night and nobody signed for it.", "Check the control box at the south end." ],
                "Inspect the gate control box.", "Field Note", [ "A remote switch is wired into the box. The gates are being used as a way in." ],
                "Clear the drones on the wall."),
        ],
        "The Lifeguard Tower (Copacabana Safehouse)", 1,
        "The Cable Car Station", "infiltration", 0, "res://scenes/gameplay/rio_cable_station.tscn",
        [],
        [ WorldModels.SeaEdge.new(WorldModels.SeaSide.SOUTH, 3000) ], {"unlock_after_mission": CityBuilder.final_mission()}))
	return _definition
