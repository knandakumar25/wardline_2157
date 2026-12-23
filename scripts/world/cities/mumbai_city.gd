class_name MumbaiCity
extends RefCounted
## Mumbai, 2157: Arjun's home, opened when Surya Prime joins the squad. Place names are real; the buildings, people and events are invented. Fights happen at works and yards, never at places of worship.

const SIGNAL := "Free Signal Collective"
const GUILD := "Reclamation Guild"
const COURIERS := "Independent Couriers"
const CIVIC := "Civic Recovery Network"
static var _definition: WorldDefinition = null


## The city as data, built on first use.
static func definition() -> WorldDefinition:
	if _definition == null:
		_definition = CityBuilder.build(CityBuilder.CitySpec.new(
        "mumbai", "mum", "Mumbai", "Surya Prime",
        [
            CityBuilder.DistrictSpec.new("Bandra Seaface", "coast", true, [ 0, 1, 2 ], "Seaface Sea Wall", "Promenade Palms"),
            CityBuilder.DistrictSpec.new("Sanjay Gandhi Reserve", "forest", false, [ 5, 6, 7 ], "Ranger Watch Tower", "Banyan Hollow"),
            CityBuilder.DistrictSpec.new("Fort Arcades", "palace", true, [ 0, 1, 2 ], "Arcade Clock Tower", "Maidan Green"),
            CityBuilder.DistrictSpec.new("Dharavi Works", "foundry", true, [ 2, 3, 4 ], "Recycling Stacks", "Cooperative Yard")
        ],
        [
            CityBuilder.PersonSpec.new("nisha", "Nisha", "Sea Wall Engineer", GUILD, "The tide doesn't care who is in charge of the city."),
            CityBuilder.PersonSpec.new("farhan", "Farhan", "Night Market Organiser", CIVIC, "If the stalls are open, the street is still ours."),
            CityBuilder.PersonSpec.new("meera", "Meera", "Reserve Ranger", GUILD, "Walk softly. The leopards here have better hearing than the drones."),
            CityBuilder.PersonSpec.new("guru_das", "Das", "Solar Instructor", COURIERS, "Arjun learned to hold a line on this very ridge."),
            CityBuilder.PersonSpec.new("pooja", "Pooja", "Train Dispatcher", COURIERS, "Seven million people ride on my timetable."),
            CityBuilder.PersonSpec.new("ravi", "Ravi", "Records Clerk", SIGNAL, "They erase a name by losing the file. I don't lose files."),
            CityBuilder.PersonSpec.new("sunita", "Sunita", "Cooperative Foreman", GUILD, "Everything the city throws away comes back through here."),
            CityBuilder.PersonSpec.new("imran", "Imran", "Workshop Apprentice", COURIERS, "Give me an hour and a bin of scrap.")
        ],
        [
            CityBuilder.QuestSpec.new(0, 0, "Salt in the Wiring", "Stop the sea wall's pumps from failing before the next high tide.", CityBuilder.QuestShape.REPAIR,
                "Speak with Nisha on the sea wall.", [ "Pump three tripped last night, and the tide is due. Something has been eating the insulation.", "Fix the junction. Then look at the yard behind it; I keep seeing lights there." ],
                "Repair the pump junction.", "Field Note", [ "The junction reseats. Along the wall, the pumps pick up one after another." ],
                "Destroy the drones at the pump yard."),
            CityBuilder.QuestSpec.new(0, 1, "Who Runs the Night Market", "Help the market decide what to do with its one generator.", CityBuilder.QuestShape.VOTE,
                "Meet Farhan at the night market.", [ "One generator, and two good reasons to want it. Everyone has shouted themselves hoarse.", "You aren't from this lane. They'll listen to you." ],
                "Decide where the generator goes.", "Market Committee", [ "The cold store or the street lights. Say which, and we will carry it there tonight." ],
                "Tell the committee your decision.", [ "It is done. The men are already lifting it." ],
                [
                    QuestModels.QuestBranchChoice.new("choice_mumbai_cold", "Run the Cold Store", "Keeps the market's food and medicine cold.", "The cold store gets the generator. The lanes stay dark.", "service_mumbai_cold"),
                    QuestModels.QuestBranchChoice.new("choice_mumbai_lights", "Light the Lanes", "Powers the street lights through the market.", "The lanes get the generator. The cold store shuts at night.", "service_mumbai_lights")
                ]),
            CityBuilder.QuestSpec.new(1, 0, "Quiet Trails", "Find out why the reserve's camera traps have stopped reporting.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Meera at the ranger post.", [ "Every camera on the north trail went dark within the hour.", "Check the relay box. Leave the wildlife alone and it will return the favour." ],
                "Examine the cut relay box.", "Field Note", [ "The cable has been cut cleanly and spliced into something else, leading uphill." ],
                "Destroy the drones at the survey camp."),
            CityBuilder.QuestSpec.new(1, 1, "Hold the Line", "Arjun returns to the ridge where he trained.", CityBuilder.QuestShape.INVESTIGATE,
                "Visit Das on the ridge.", [ "You still plant your left foot late, Arjun.", "Your old array logs are in the instructor's hut. Someone has been asking after them." ],
                "Recover the array logs.", "Arjun", [ "Every morning for six years, written down. He kept all of it." ],
                "Stop the salvage drones at the array.", null, null, true),
            CityBuilder.QuestSpec.new(2, 0, "Late Trains", "Find out who has been changing the suburban timetable.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Pooja at the control room.", [ "Three trains were held for no reason this morning. Nobody here held them.", "The signal cabinet by the arcade has been opened. Take a look." ],
                "Inspect the signal cabinet.", "Field Note", [ "A small unit clipped inside is feeding the line false stops. Its receiver points at the depot." ],
                "Destroy the drones at the rail depot."),
            CityBuilder.QuestSpec.new(2, 1, "The Lost Files", "Get a box of residents' records to safety.", CityBuilder.QuestShape.DELIVER,
                "Meet Ravi at the records office.", [ "These are birth records for a whole ward. There is one copy.", "Take them across the green to the courier. Don't stop." ],
                "Hand the records to the courier.", "Field Note", [ "The courier takes the box without a word and is gone down the arcade." ],
                "Clear the drones that followed you."),
            CityBuilder.QuestSpec.new(3, 0, "Dead Line", "Restart a stalled recycling line.", CityBuilder.QuestShape.REPAIR,
                "Speak with Sunita at the cooperative gate.", [ "No line, no pay, and it is the end of the month.", "The drive has jammed at the sorting shed. Clear it and we are running." ],
                "Clear the jammed sorting drive.", "Field Note", [ "The belt lurches, catches, and starts to run." ],
                "Destroy the drones at the scrap yard."),
            CityBuilder.QuestSpec.new(3, 1, "Spare Parts", "Carry rebuilt parts to a clinic that needs them.", CityBuilder.QuestShape.DELIVER,
                "Meet Imran at the workshop.", [ "I rebuilt the clinic's oxygen valve out of three broken ones.", "It needs to get there today, and my bicycle has been stolen." ],
                "Deliver the valve to the clinic.", "Field Note", [ "The nurse tests it twice, nods, and goes straight back inside." ],
                "Drive off the drones at the back lane.")
        ],
        "The Bombay Hearth (Fort Safehouse)", 2,
        "The Viaduct Grid", "sabotage", 3, "res://scenes/gameplay/mumbai_viaduct_grid.tscn",
        [ WorldPoint.new(16400, 0), WorldPoint.new(15600, 12000), WorldPoint.new(16400, 22000), WorldPoint.new(15800, 32000) ],
        [ WorldModels.SeaEdge.new(WorldModels.SeaSide.WEST, 3000) ]))
	return _definition
