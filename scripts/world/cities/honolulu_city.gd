class_name HonoluluCity
extends RefCounted
## Honolulu, 2157: Kiana's home, opened when Oceanus joins the squad. Place names are real; the buildings, people and events are invented. Fights happen at works and yards, never at sacred sites.

const SIGNAL := "Free Signal Collective"
const GUILD := "Reclamation Guild"
const COURIERS := "Independent Couriers"
const CIVIC := "Civic Recovery Network"
static var _definition: WorldDefinition = null


## The city as data, built on first use.
static func definition() -> WorldDefinition:
	if _definition == null:
		_definition = CityBuilder.build(CityBuilder.CitySpec.new(
        "honolulu", "hon", "Honolulu", "Oceanus",
        [
            CityBuilder.DistrictSpec.new("Kalihi Works", "foundry", true, [ 2, 3, 4 ], "Kalihi Pump Hall", "Stream Cut Gardens"),
            CityBuilder.DistrictSpec.new("Manoa Valley", "forest", false, [ 5, 6, 7 ], "Valley Weather Mast", "Rain Fern Walk"),
            CityBuilder.DistrictSpec.new("Chinatown Harbor", "harbor", true, [ 0, 1, 2 ], "Harbor Light Tower", "Lei Sellers' Lane"),
            CityBuilder.DistrictSpec.new("Waikiki Strand", "coast", true, [ 0, 1, 7 ], "Strand Sea Gate", "Outrigger Beach")
        ],
        [
            CityBuilder.PersonSpec.new("keoni", "Keoni", "Pump Hall Engineer", GUILD, "The valley sends the water down. We make sure it goes somewhere."),
            CityBuilder.PersonSpec.new("leilani", "Leilani", "Yard Mechanic", COURIERS, "If it floats or rolls, I can probably get it moving."),
            CityBuilder.PersonSpec.new("makani", "Makani", "Weather Watcher", SIGNAL, "The rain here keeps better records than the government did."),
            CityBuilder.PersonSpec.new("tutu_hale", "Tutu Hale", "Retired Navigator", CIVIC, "Kiana learned her stars on my porch."),
            CityBuilder.PersonSpec.new("akira", "Akira", "Harbor Pilot", COURIERS, "Every ship in this harbor owes me a favour."),
            CityBuilder.PersonSpec.new("mei", "Mei", "Lane Shopkeeper", CIVIC, "My family has kept this counter for two hundred years."),
            CityBuilder.PersonSpec.new("kai", "Kai", "Beach Patrol Captain", CIVIC, "Nobody drowns on my watch. Nobody."),
            CityBuilder.PersonSpec.new("noelani", "Noelani", "Canoe Builder", GUILD, "A good hull remembers the tree.")
        ],
        [
            CityBuilder.QuestSpec.new(0, 0, "High Water", "Keep the Kalihi pumps running through the rains.", CityBuilder.QuestShape.REPAIR,
                "Speak with Keoni at the pump hall.", [ "We are one storm from having the stream in people's kitchens.", "The main feed has shorted. Fix it, and then see what is prowling the intake." ],
                "Repair the main pump feed.", "Field Note", [ "The feed holds. Deep under the floor, the big pumps begin to turn." ],
                "Destroy the drones at the intake."),
            CityBuilder.QuestSpec.new(0, 1, "Parts Run", "Get salvaged parts across the yards.", CityBuilder.QuestShape.DELIVER,
                "Meet Leilani in the yard.", [ "I have the bearings the ferry needs. The ferry crew has the fuel I need.", "Run these over to them, would you?" ],
                "Deliver the bearings to the ferry crew.", "Field Note", [ "The crew unloads a drum of fuel in exchange and points down the road, frowning." ],
                "Clear the drones on the yard road."),
            CityBuilder.QuestSpec.new(1, 0, "False Forecast", "Find out why the valley's rain gauges are lying.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Makani at the weather mast.", [ "My gauges say dry. My boots say otherwise.", "Somebody is rewriting the numbers before they reach the town. Check the line." ],
                "Examine the rain gauge line.", "Field Note", [ "A clip on the line replaces every reading with a neat, false zero." ],
                "Destroy the drones at the survey post."),
            CityBuilder.QuestSpec.new(1, 1, "The Star Book", "Kiana recovers her teacher's navigation notes.", CityBuilder.QuestShape.INVESTIGATE,
                "Visit Tutu Hale.", [ "You came back thinner, Kiana. Sit down.", "My star book is in the old boathouse store. Fetch it before the collectors do." ],
                "Find the star book.", "Kiana", [ "Every swell and every star, in her small square hand. I will carry this home." ],
                "Stop the collection drones up the valley.", null, null, true),
            CityBuilder.QuestSpec.new(2, 0, "Dark Light", "Restore the harbor light before the fishing fleet returns.", CityBuilder.QuestShape.REPAIR,
                "Speak with Akira at the pilot's office.", [ "The light went out at sundown and the fleet is due by midnight.", "The lamp feed is at the foot of the tower. Please be quick." ],
                "Repair the harbor lamp feed.", "Field Note", [ "The light swings back across the water. Far out, a horn answers." ],
                "Destroy the drones at the pier sheds."),
            CityBuilder.QuestSpec.new(2, 1, "The Last Shipment", "Help the lane decide who receives the last shipment of rice.", CityBuilder.QuestShape.VOTE,
                "Meet Mei at her counter.", [ "One shipment. The school kitchen wants it and so do the old people's homes.", "We've all known each other too long to decide this fairly." ],
                "Decide who receives the shipment.", "Lane Association", [ "School or elders. We will abide by it." ],
                "Tell the association your decision.", [ "It is agreed. The carts go at first light." ],
                [
                    QuestModels.QuestBranchChoice.new("choice_honolulu_school", "Feed the School Kitchen", "Sends the rice to the school kitchen.", "The children eat this month. The elders' homes run short.", "service_honolulu_school"),
                    QuestModels.QuestBranchChoice.new("choice_honolulu_elders", "Supply the Elders' Homes", "Sends the rice to the elders' homes.", "The elders eat this month. The school kitchen runs short.", "service_honolulu_elders")
                ]),
            CityBuilder.QuestSpec.new(3, 0, "Warning Lines", "Bring the beach warning sirens back online.", CityBuilder.QuestShape.REPAIR,
                "Speak with Kai at the patrol hut.", [ "A siren that doesn't sound is worse than none, because people trust it.", "The line is down by the sea gate." ],
                "Repair the siren line.", "Field Note", [ "A short test note rolls down the strand and fades." ],
                "Destroy the drones at the sea gate yard."),
            CityBuilder.QuestSpec.new(3, 1, "Hull Timber", "Bring timber safely to the canoe sheds.", CityBuilder.QuestShape.DELIVER,
                "Meet Noelani at the shed.", [ "This is the last of the koa I will see in my life.", "Take the marked planks to the far shed. Watch the corners." ],
                "Deliver the planks to the far shed.", "Field Note", [ "The planks are stacked with care. Behind you, something hums over the sand." ],
                "Drive off the drones at the far shed.")
        ],
        "Kapa Hale (Chinatown Safehouse)", 2,
        "The Pumping Station", "defense", 0, "res://scenes/gameplay/honolulu_pumping_station.tscn",
        [ WorldPoint.new(15600, 0), WorldPoint.new(16400, 11000), WorldPoint.new(15600, 22000), WorldPoint.new(16200, 32000) ],
        [ WorldModels.SeaEdge.new(WorldModels.SeaSide.SOUTH, 3000) ]))
	return _definition
