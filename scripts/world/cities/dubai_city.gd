class_name DubaiCity
extends RefCounted
## Dubai, 2157: Zayd's home, opened when Mirage Blade joins the squad. Place names are real; the buildings, people and events are invented, and no real institution appears. Fights happen at works and yards only.

const SIGNAL := "Free Signal Collective"
const GUILD := "Reclamation Guild"
const COURIERS := "Independent Couriers"
const CIVIC := "Civic Recovery Network"
static var _definition: WorldDefinition = null


## The city as data, built on first use.
static func definition() -> WorldDefinition:
	if _definition == null:
		_definition = CityBuilder.build(CityBuilder.CitySpec.new(
        "dubai", "dub", "Dubai", "Mirage Blade",
        [
            CityBuilder.DistrictSpec.new("Jebel Ali Docks", "foundry", true, [ 2, 3, 4 ], "Dock Crane Row", "Mangrove Basin"),
            CityBuilder.DistrictSpec.new("Deira Souks", "palace", true, [ 0, 1, 2 ], "Wind Tower Arcade", "Spice Lane"),
            CityBuilder.DistrictSpec.new("Al Marmoom Dunes", "desert", false, [ 5, 6, 7 ], "Dune Survey Tower", "Oryx Springs"),
            CityBuilder.DistrictSpec.new("Creekside Towers", "tower", true, [ 0, 1, 2 ], "Creek Span", "Dhow Quay")
        ],
        [
            CityBuilder.PersonSpec.new("salma", "Salma", "Crane Operator", GUILD, "From up there, everyone looks like they're late."),
            CityBuilder.PersonSpec.new("yousef", "Yousef", "Stevedore Foreman", COURIERS, "We move it, whatever it is, whoever owns it."),
            CityBuilder.PersonSpec.new("hessa", "Hessa", "Textile Trader", CIVIC, "A city is a market that decided to stay."),
            CityBuilder.PersonSpec.new("omar", "Omar", "Spice Merchant", COURIERS, "Smell that? That's four hundred kilometres of smuggling."),
            CityBuilder.PersonSpec.new("rashid", "Rashid", "Desert Guide", GUILD, "The dune you crossed yesterday isn't there today."),
            CityBuilder.PersonSpec.new("uncle_nabil", "Nabil", "Old Falconer", CIVIC, "Zayd never could keep still long enough for the birds."),
            CityBuilder.PersonSpec.new("aisha", "Aisha", "Water Clerk", SIGNAL, "Every litre in this city has a line in my ledger."),
            CityBuilder.PersonSpec.new("hamad", "Hamad", "Abra Skipper", COURIERS, "One dirham to cross. It has been one dirham for a century.")
        ],
        [
            CityBuilder.QuestSpec.new(0, 0, "Dead Cranes", "Get the dock cranes moving again.", CityBuilder.QuestShape.REPAIR,
                "Speak with Salma at crane row.", [ "All six froze at the same second. That isn't a fault, that's a command.", "Reset the control bus and they'll answer to us again." ],
                "Reset the crane control bus.", "Field Note", [ "One by one the booms shudder and swing back under their operators' hands." ],
                "Destroy the drones in the container yard."),
            CityBuilder.QuestSpec.new(0, 1, "Unlisted Cargo", "Find out what the occupation is shipping through the docks.", CityBuilder.QuestShape.INVESTIGATE,
                "Meet Yousef on the quay.", [ "There is a container on my manifest that weighs nothing and has four guards.", "Have a look at it for me. Quietly." ],
                "Inspect the unlisted container.", "Field Note", [ "Inside are racks of blank identity cards, thousands of them, ready to be issued." ],
                "Destroy the guard drones on the quay."),
            CityBuilder.QuestSpec.new(1, 0, "Price of Water", "Help the souk decide how to spend its reserve.", CityBuilder.QuestShape.VOTE,
                "Speak with Hessa in the arcade.", [ "The traders' fund can buy one thing this season, and there are two things we need.", "You've seen how other places do it. Choose." ],
                "Decide how the fund is spent.", "Traders' Council", [ "Water tanks or cooling for the arcades. Name it." ],
                "Tell the council your decision.", [ "So be it. We will place the order tonight." ],
                [
                    QuestModels.QuestBranchChoice.new("choice_dubai_tanks", "Buy Water Tanks", "Buys reserve tanks for the souk's households.", "The tanks are filled before summer. The arcades stay hot.", "service_dubai_tanks"),
                    QuestModels.QuestBranchChoice.new("choice_dubai_cooling", "Cool the Arcades", "Repairs the cooling in the covered arcades.", "The arcades are bearable this summer. The tanks wait.", "service_dubai_cooling")
                ]),
            CityBuilder.QuestSpec.new(1, 1, "Sealed Sacks", "Get a smuggled shipment of medicine past the checkpoint.", CityBuilder.QuestShape.DELIVER,
                "Meet Omar on Spice Lane.", [ "Nobody searches a sack of cardamom twice. The smell gets into their filters.", "Take these to the clinic door at the end of the lane." ],
                "Deliver the sacks to the clinic.", "Field Note", [ "A hand takes the sacks through the door. Further up the lane, a checkpoint drone turns." ],
                "Clear the checkpoint drones."),
            CityBuilder.QuestSpec.new(2, 0, "Moved Markers", "Find out who moved the desert route markers.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Rashid at the camp.", [ "Two caravans lost this month. Somebody has been moving the markers at night.", "Go and look at the last one that I trust." ],
                "Examine the route marker.", "Field Note", [ "Its base is freshly dug, and a broadcast unit has been buried beneath it." ],
                "Destroy the drones at the survey tower."),
            CityBuilder.QuestSpec.new(2, 1, "The Falcon's Ledger", "Zayd recovers the record of his family's lost land.", CityBuilder.QuestShape.INVESTIGATE,
                "Visit Nabil at the mews.", [ "Stand still, Zayd. You frighten the birds.", "Your father's ledger is in the buried store by the springs. Bring it before the wind or the machines do." ],
                "Recover the ledger.", "Zayd", [ "Every well and every boundary. They said none of this was ever written down." ],
                "Stop the salvage drones in the dunes.", null, null, true),
            CityBuilder.QuestSpec.new(3, 0, "Short Measures", "Find who has been skimming the district's water.", CityBuilder.QuestShape.REPAIR,
                "Speak with Aisha at the water office.", [ "The towers are drawing a tenth more than the meters report.", "Fix the bypass valve in the basement and the numbers will be honest again." ],
                "Close the bypass valve.", "Field Note", [ "The needle on the main settles. Somewhere above you, an alarm starts." ],
                "Destroy the drones in the service yard."),
            CityBuilder.QuestSpec.new(3, 1, "Across the Creek", "See a family's documents safely across the water.", CityBuilder.QuestShape.DELIVER,
                "Meet Hamad at the quay.", [ "This family needs its papers on the other side before the office closes.", "I can take the boat. You take the papers over the span." ],
                "Carry the papers to the far quay.", "Field Note", [ "The papers reach the far side with an hour to spare, and so does something else." ],
                "Drive off the drones on the far quay.")
        ],
        "The Barjeel House (Creekside Safehouse)", 3,
        "The Salt Plant", "infiltration", 0, "res://scenes/gameplay/dubai_salt_plant.tscn",
        [ WorldPoint.new(16300, 0), WorldPoint.new(15700, 10000), WorldPoint.new(16400, 21000), WorldPoint.new(15700, 32000) ],
        [ WorldModels.SeaEdge.new(WorldModels.SeaSide.NORTH, 3000) ]))
	return _definition
