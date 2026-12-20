class_name BeirutCity
extends RefCounted
## Beirut, 2157: Maya's home, opened when Aura Phoenicia joins the squad. Place names are real; the buildings, people and events are invented, and the story refers to no real war, disaster or political group. Fights happen at works and yards only.

const SIGNAL := "Free Signal Collective"
const GUILD := "Reclamation Guild"
const COURIERS := "Independent Couriers"
const CIVIC := "Civic Recovery Network"
static var _definition: WorldDefinition = null


## The city as data, built on first use.
static func definition() -> WorldDefinition:
	if _definition == null:
		_definition = CityBuilder.build(CityBuilder.CitySpec.new(
        "beirut", "bei", "Beirut", "Aura Phoenicia",
        [
            CityBuilder.DistrictSpec.new("Harbor Works", "foundry", true, [ 2, 3, 4 ], "Harbor Crane Row", "Fishers' Basin"),
            CityBuilder.DistrictSpec.new("Gemmayzeh Steps", "palace", true, [ 0, 1, 2 ], "Stairway Arcade", "Jasmine Courtyard"),
            CityBuilder.DistrictSpec.new("Hamra", "tower", true, [ 0, 1, 2 ], "Cinema Marquee", "Bookseller's Corner"),
            CityBuilder.DistrictSpec.new("Qadisha Road", "highland", false, [ 5, 6, 7 ], "Valley Lookout", "Cedar Stand")
        ],
        [
            CityBuilder.PersonSpec.new("elias", "Elias", "Hoist Operator", GUILD, "Everything this city eats comes past my window."),
            CityBuilder.PersonSpec.new("rima", "Rima", "Fishers' Union Clerk", CIVIC, "Ask me anything about nets, tides or who owes who."),
            CityBuilder.PersonSpec.new("layal", "Layal", "Luthier", SIGNAL, "Every instrument here was rescued from somewhere."),
            CityBuilder.PersonSpec.new("georges", "Georges", "Café Owner", CIVIC, "Sit. Nothing is so urgent it can't have coffee first."),
            CityBuilder.PersonSpec.new("nour", "Nour", "Projectionist", SIGNAL, "I've got film nobody is supposed to have seen."),
            CityBuilder.PersonSpec.new("sitt_salwa", "Salwa", "Retired Voice Teacher", CIVIC, "Maya could shatter a glass at nine. I have the bill."),
            CityBuilder.PersonSpec.new("karim", "Karim", "Mule Driver", COURIERS, "No road up there is a road for long."),
            CityBuilder.PersonSpec.new("hala", "Hala", "Cedar Warden", GUILD, "These trees were old when this language was young.")
        ],
        [
            CityBuilder.QuestSpec.new(0, 0, "The Stuck Hoist", "Get the harbor's cargo hoist working before the ship leaves.", CityBuilder.QuestShape.REPAIR,
                "Speak with Elias at the hoist.", [ "There's a ship with a month of clinic supplies on it, and I can't reach it.", "Reconnect the winch and I will have it ashore by dark." ],
                "Reconnect the hoist winch.", "Field Note", [ "The cable takes the load, and the first sling comes up swaying." ],
                "Destroy the drones on the cargo quay."),
            CityBuilder.QuestSpec.new(0, 1, "Who Gets the Berths", "Help the union decide how to share the repaired berths.", CityBuilder.QuestShape.VOTE,
                "Meet Rima at the union office.", [ "Two berths are repaired. The fishers want them, and so do the ferry crews.", "They've agreed on only one thing: that you should decide." ],
                "Decide who gets the berths.", "Harbor Union", [ "The boats or the ferries. Say it plainly." ],
                "Tell the union your decision.", [ "Written and signed. Nobody is pleased, so it's probably fair." ],
                [
                    QuestModels.QuestBranchChoice.new("choice_beirut_fishers", "Give Berths to the Fishers", "Reserves the berths for the fishing boats.", "The fishing fleet can land its catch. The ferries keep queueing.", "service_beirut_fishers"),
                    QuestModels.QuestBranchChoice.new("choice_beirut_ferries", "Give Berths to the Ferries", "Reserves the berths for passenger ferries.", "The ferries run on time. The fishers land less.", "service_beirut_ferries")
                ]),
            CityBuilder.QuestSpec.new(1, 0, "Silent Strings", "Find out who has been breaking into the instrument workshops.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Layal at the workshop.", [ "They took nothing but my recordings of old songs.", "Look at the back door. There's something odd about the lock." ],
                "Examine the workshop door.", "Field Note", [ "The lock has been opened by a machine, and it has left a tracking tag behind." ],
                "Destroy the drones in the back lane."),
            CityBuilder.QuestSpec.new(1, 1, "Coffee for the Stairs", "Carry supplies up to the households on the steps.", CityBuilder.QuestShape.DELIVER,
                "Meet Georges at the café.", [ "The old people at the top of the steps can't come down any more.", "So the shopping goes up. Today, that means you." ],
                "Carry the basket up the steps.", "Field Note", [ "A door opens at the top, and you are thanked at some length. Then the street goes quiet." ],
                "Clear the drones at the top of the steps."),
            CityBuilder.QuestSpec.new(2, 0, "Forbidden Reel", "Keep a banned film out of the censors' hands.", CityBuilder.QuestShape.DELIVER,
                "Speak with Nour in the booth.", [ "It's the last print. They've offered a reward for it.", "Take it to the bookseller on the corner. He will know what to do." ],
                "Deliver the reel to the bookseller.", "Field Note", [ "The can vanishes behind a shelf of dictionaries. A censor drone drifts past the window." ],
                "Destroy the censor drones in the street."),
            CityBuilder.QuestSpec.new(2, 1, "A Voice Remembered", "Maya recovers her teacher's archive of recordings.", CityBuilder.QuestShape.INVESTIGATE,
                "Visit Salwa.", [ "Stand up straight, Maya. Breathe from where I told you.", "My recordings are in the conservatory's cellar. They've been coming for voices now." ],
                "Recover the recordings.", "Maya", [ "Thirty years of students, every one of them nine years old and terrified. I can hear myself." ],
                "Stop the collection drones in the courtyard.", null, null, true),
            CityBuilder.QuestSpec.new(3, 0, "Rockfall", "Reopen the mountain road's signal line.", CityBuilder.QuestShape.REPAIR,
                "Speak with Karim at the road head.", [ "The road's signal line went with the last rockfall. Nobody can warn anybody now.", "Splice it at the junction box up ahead." ],
                "Splice the road signal line.", "Field Note", [ "A green light comes on, far up the valley." ],
                "Destroy the drones at the road camp."),
            CityBuilder.QuestSpec.new(3, 1, "Marked Trees", "Find out who has been marking the oldest cedars.", CityBuilder.QuestShape.INVESTIGATE,
                "Meet Hala among the cedars.", [ "Someone's been marking the oldest trees with paint I don't recognise.", "Look at the marks by the nursery fence, and tell me I'm imagining it." ],
                "Examine the marked trees.", "Field Note", [ "The paint hides a survey tag. Each marked tree is listed for removal." ],
                "Destroy the survey drones by the nursery.")
        ],
        "Beit Yasmine (Hamra Safehouse)", 2,
        "The Broadcast Tower", "recovery", 0, "res://scenes/gameplay/beirut_broadcast_tower.tscn",
        [ WorldPoint.new(16300, 0), WorldPoint.new(15700, 12000), WorldPoint.new(16300, 21000), WorldPoint.new(15800, 32000) ],
        [ WorldModels.SeaEdge.new(WorldModels.SeaSide.WEST, 3000) ],
        {"second_operation": CityBuilder.OperationSpec.new("The Cedar Depot", "recovery", 3, "res://scenes/gameplay/beirut_cedar_depot.tscn")}))
	return _definition
