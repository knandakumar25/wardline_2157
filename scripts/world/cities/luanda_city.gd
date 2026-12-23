class_name LuandaCity
extends RefCounted
## Luanda, 2157: King Tariq's home, opened when Apex Titan joins the squad. Place names are real; the buildings, people and events are invented. Fights happen at works and yards, never at places of worship or memorials.

const SIGNAL := "Free Signal Collective"
const GUILD := "Reclamation Guild"
const COURIERS := "Independent Couriers"
const CIVIC := "Civic Recovery Network"
static var _definition: WorldDefinition = null


## The city as data, built on first use.
static func definition() -> WorldDefinition:
	if _definition == null:
		_definition = CityBuilder.build(CityBuilder.CitySpec.new(
        "luanda", "lua", "Luanda", "Apex Titan",
        [
            CityBuilder.DistrictSpec.new("Ilha Causeway", "coast", true, [ 0, 1, 7 ], "Causeway Toll Gate", "Sandbar Palms"),
            CityBuilder.DistrictSpec.new("Viana Works", "foundry", true, [ 2, 3, 4 ], "Viana Rail Shed", "Workers' Garden"),
            CityBuilder.DistrictSpec.new("Baixa", "palace", true, [ 0, 1, 2 ], "Marginal Clock Arch", "Bay Promenade"),
            CityBuilder.DistrictSpec.new("Kissama Edge", "solar", false, [ 5, 6, 7 ], "Reserve Lookout", "Baobab Stand")
        ],
        [
            CityBuilder.PersonSpec.new("ngola", "Ngola", "Causeway Keeper", CIVIC, "One road on, one road off. I watch both."),
            CityBuilder.PersonSpec.new("lucinda", "Lucinda", "Fish Market Elder", CIVIC, "The sea feeds us, on the days it feels like it."),
            CityBuilder.PersonSpec.new("mateus", "Mateus", "Rail Shed Mechanic", GUILD, "That engine is older than my grandmother and twice as stubborn."),
            CityBuilder.PersonSpec.new("ana", "Ana", "Shift Steward", GUILD, "Nobody here works for free. Not any more."),
            CityBuilder.PersonSpec.new("domingas", "Domingas", "Radio Host", SIGNAL, "Good evening, Luanda. Still here? Good."),
            CityBuilder.PersonSpec.new("paulo", "Paulo", "Tram Conductor", COURIERS, "Mind the step. Mind the drones."),
            CityBuilder.PersonSpec.new("mestre_kandimba", "Kandimba", "Wrestling Master", CIVIC, "Tariq threw me once. He has told everybody."),
            CityBuilder.PersonSpec.new("zola", "Zola", "Reserve Warden", GUILD, "The elephants have come back. Don't tell the machines.")
        ],
        [
            CityBuilder.QuestSpec.new(0, 0, "Toll Without a Keeper", "Find out who is operating the causeway gate remotely.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Ngola at the gate.", [ "The gate opened by itself last night, and closed again after a convoy.", "Check the control box. I have only got the one good knee." ],
                "Inspect the gate control box.", "Field Note", [ "A second set of wires leads out of the box and along the sea wall." ],
                "Destroy the drones along the sea wall."),
            CityBuilder.QuestSpec.new(0, 1, "Ice for the Boats", "Help the fish market decide how to use its repaired plant.", CityBuilder.QuestShape.VOTE,
                "Meet Lucinda at the market.", [ "The plant can make ice or clean water this season. It can't manage both.", "The market can't agree. You decide." ],
                "Decide what the plant makes.", "Market Women's Council", [ "Ice or water. Speak up, we are busy." ],
                "Tell the council your decision.", [ "Good. It's done, then. Now buy some fish." ],
                [
                    QuestModels.QuestBranchChoice.new("choice_luanda_ice", "Make Ice for the Boats", "Runs the plant for the fishing fleet.", "The catch keeps and the boats earn. Clean water stays scarce.", "service_luanda_ice"),
                    QuestModels.QuestBranchChoice.new("choice_luanda_water", "Make Clean Water", "Runs the plant for drinking water.", "The neighbourhood drinks safely. The fleet sells less.", "service_luanda_water")
                ]),
            CityBuilder.QuestSpec.new(1, 0, "Stalled Engine", "Get the old freight engine running.", CityBuilder.QuestShape.REPAIR,
                "Speak with Mateus at the shed.", [ "She has to haul the grain tomorrow, and her starter has gone.", "Fit this. Then deal with whatever has been scratching at my doors." ],
                "Fit the engine starter.", "Field Note", [ "The engine coughs twice, then settles to a heavy, even beat." ],
                "Destroy the drones in the rail yard."),
            CityBuilder.QuestSpec.new(1, 1, "Pay Packets", "Bring the workers' wages safely through the yards.", CityBuilder.QuestShape.DELIVER,
                "Meet Ana at the union hall.", [ "Three hundred pay packets, and they've robbed us twice this year.", "Get them to the pay window. I will walk the other way with an empty bag." ],
                "Deliver the wages to the pay window.", "Field Note", [ "The queue at the window lets out a long breath. Behind the sheds, engines whine." ],
                "Clear the drones behind the sheds."),
            CityBuilder.QuestSpec.new(2, 0, "On the Air", "Bring a banned radio station back on the air.", CityBuilder.QuestShape.REPAIR,
                "Speak with Domingas in the studio.", [ "They cut my transmitter feed in the middle of a song. That is unforgivable.", "Mend the line on the roof, and I can finish it." ],
                "Repair the transmitter line.", "Field Note", [ "Far below, every radio on the street takes up the same song again." ],
                "Destroy the drones hunting the signal."),
            CityBuilder.QuestSpec.new(2, 1, "Last Tram", "Get a family out on the last tram.", CityBuilder.QuestShape.DELIVER,
                "Meet Paulo at the terminus.", [ "Their papers have been flagged. They need to reach the far stop tonight.", "Carry their bag ahead; it's the bag the scanners look for." ],
                "Carry the bag to the far stop.", "Field Note", [ "The tram arrives with its passengers safe. The scanner drones arrive just after it." ],
                "Destroy the scanner drones at the stop."),
            CityBuilder.QuestSpec.new(3, 0, "Trophy Hunters", "Stop salvagers trapping the reserve's returning herd.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Zola at the lookout.", [ "Someone's been putting sensor stakes along the elephant route.", "Pull one and tell me what it is reporting to." ],
                "Examine a sensor stake.", "Field Note", [ "The stake is transmitting the herd's position to a camp to the east." ],
                "Destroy the drones at the salvage camp."),
            CityBuilder.QuestSpec.new(3, 1, "The Heavy Hand", "Tariq faces the man who taught him to wrestle.", CityBuilder.QuestShape.INVESTIGATE,
                "Visit Kandimba.", [ "So, the king comes back. Your balance is still terrible.", "The old club's trophies were moved to a shed by the road. Your name is on most of them. Go and see." ],
                "Find the club's records.", "Tariq", [ "Every bout. Every loss, too. He made sure of that." ],
                "Stop the salvage drones on the road.", null, null, true)
        ],
        "Casa da Baía (Baixa Safehouse)", 2,
        "The Power Station", "sabotage", 1, "res://scenes/gameplay/luanda_power_station.tscn",
        [ WorldPoint.new(15800, 0), WorldPoint.new(16400, 13000), WorldPoint.new(15700, 23000), WorldPoint.new(16300, 32000) ],
        [ WorldModels.SeaEdge.new(WorldModels.SeaSide.WEST, 3000) ]))
	return _definition
