class_name SydneyCity
extends RefCounted
## Sydney, 2157: a post-campaign city with no home operative. Place names are real; the buildings, people and events are invented, and no real institution appears. Fights happen at works, depots and gantries only.

const DOCKS := "Bay Dock Union"
const RIDGE := "Ridge Fire Watch"
const FERRY := "Ferry Guild"
const BRIDGE := "Bridge Operators"
static var _definition: WorldDefinition = null


## The city as data, built on first use.
static func definition() -> WorldDefinition:
	if _definition == null:
		_definition = CityBuilder.build(CityBuilder.CitySpec.new(
        "sydney", "syd", "Sydney", null,
        [
            CityBuilder.DistrictSpec.new("Harbour Bridge Quarter", "coast", true, [ 0, 1, 2 ], "Bridge Control Room", "Ferry Wharf"),
            CityBuilder.DistrictSpec.new("Western Suburbs", "tower", true, [ 0, 1, 2 ], "Transit Depot", "Backyard Pool Row"),
            CityBuilder.DistrictSpec.new("Blue Mountains Ridge", "forest", false, [ 5, 6, 7 ], "Fire Watch Tower", "Sisters Overlook"),
            CityBuilder.DistrictSpec.new("Botany Bay Docks", "foundry", true, [ 2, 3, 4 ], "Container Gantry", "Salt Flats")
        ],
        [
            CityBuilder.PersonSpec.new("noelle", "Noelle", "Bridge Operator", BRIDGE, "Six lanes, one gate, and now a fourth party deciding who crosses."),
            CityBuilder.PersonSpec.new("kai", "Kai", "Ferry Deckhand", FERRY, "The harbour is the only road they have not learned to close."),
            CityBuilder.PersonSpec.new("priya", "Priya", "Depot Controller", BRIDGE, "Trams run on time. That is the problem. Somebody is timing them."),
            CityBuilder.PersonSpec.new("bruce", "Bruce", "Pool Cleaner", FERRY, "I know every backyard from the air. Every fence and every drone."),
            CityBuilder.PersonSpec.new("alinta", "Alinta", "Fire Watcher", RIDGE, "Smoke on the ridge is never just smoke any more."),
            CityBuilder.PersonSpec.new("dale", "Dale", "Track Ranger", RIDGE, "I walk the ridge trail every dawn. Today the trail walked back."),
            CityBuilder.PersonSpec.new("sione", "Sione", "Gantry Driver", DOCKS, "I move boxes for people who do not read the labels."),
            CityBuilder.PersonSpec.new("tess", "Tess", "Salt Worker", DOCKS, "The flats look empty. They are not, and neither are the trucks.")
        ],
        [
            CityBuilder.QuestSpec.new(0, 0, "Locked Lanes", "Reopen the bridge control room.", CityBuilder.QuestShape.REPAIR,
                "Speak with Noelle at the control room.", [ "The lanes froze at dawn and the gate will not reset.", "Reboot the lane controller in the basement." ],
                "Reboot the lane controller.", "Field Note", [ "The lanes click open one at a time. Above you, a drone sweeps the deck." ],
                "Destroy the drones on the bridge deck."),
            CityBuilder.QuestSpec.new(0, 1, "Wharf Whisper", "Find who is watching the ferry wharf.", CityBuilder.QuestShape.INVESTIGATE,
                "Meet Kai at the wharf.", [ "There is a camera on the pylon that was not there on Monday.", "Take a look at the housing." ],
                "Inspect the camera housing.", "Field Note", [ "The camera feeds a hidden relay that reports every boarding." ],
                "Clear the watcher drones on the wharf."),
            CityBuilder.QuestSpec.new(1, 0, "Early Tram", "Find why the trams are timed to the second.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Priya at the depot.", [ "Every tram arrives the same second and I did not set that.", "Look at the master clock on the gantry." ],
                "Inspect the master clock.", "Field Note", [ "A broadcast chip has been wired into the clock. Someone is steering the whole line." ],
                "Destroy the drones around the depot."),
            CityBuilder.QuestSpec.new(1, 1, "Pool Row Pickup", "Carry a package between two backyards.", CityBuilder.QuestShape.DELIVER,
                "Meet Bruce on Pool Row.", [ "The fences are the only cover left.", "Take this to the green gate at the end of the row." ],
                "Carry the package to the green gate.", "Field Note", [ "The package is taken in. A scout drone drops over the fence." ],
                "Drive off the scout drones."),
            CityBuilder.QuestSpec.new(2, 0, "Smoke Signal", "Find who started a signal fire on the ridge.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Alinta at the tower.", [ "The smoke is blue and it rises in a straight line.", "Check the burn barrel at the lookout." ],
                "Examine the burn barrel.", "Field Note", [ "Under the ash is a beacon, still sending a call to the machines down the valley." ],
                "Destroy the drones around the lookout."),
            CityBuilder.QuestSpec.new(2, 1, "Ridge Trail", "Clear a trail for evacuating families.", CityBuilder.QuestShape.REPAIR,
                "Visit Dale at the trailhead.", [ "A rockfall has shut the lower trail, and the barrier will not lift.", "Jam the barrier open at the second bend." ],
                "Open the trail barrier.", "Field Note", [ "The barrier swings up. Down the trail you can hear the drones coming." ],
                "Stop the hunter drones on the trail."),
            CityBuilder.QuestSpec.new(3, 0, "Gantry Seven", "Find what is hidden on the container gantry.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Sione at the gantry.", [ "Gantry seven has been locked off and it is not on my schedule.", "Open the access hatch and look." ],
                "Inspect the access hatch.", "Field Note", [ "Stacked inside are drone cradles, hundreds of them, still warm." ],
                "Destroy the drones guarding the gantry."),
            CityBuilder.QuestSpec.new(3, 1, "Salt Run", "Carry a water sample across the flats.", CityBuilder.QuestShape.DELIVER,
                "Meet Tess at the salt pans.", [ "The sample proves what they are dumping and I need it in the lab by dark.", "Cross the flats on the marker line." ],
                "Carry the sample to the lab.", "Field Note", [ "The sample is logged. A hauler drone has followed you across the flats." ],
                "Stop the hauler drones on the flats."),
        ],
        "The Harbour Loft (Sydney Safehouse)", 0,
        "The Botany Terminal", "infiltration", 3, "res://scenes/gameplay/sydney_botany_terminal.tscn",
        [],
        [ WorldModels.SeaEdge.new(WorldModels.SeaSide.EAST, 3000) ], {"unlock_after_mission": CityBuilder.final_mission()}))
	return _definition
