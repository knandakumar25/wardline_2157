class_name ReykjavikCity
extends RefCounted
## Reykjavik, 2157: a post-campaign city with no home operative. Place names are real; the buildings, people and events are invented, and no real institution appears. Fights happen at works, masts and depots only.

const LAVA := "Lava Plain Surveyors"
const HEIGHTS := "Colour Stair Residents"
const STEAM := "Steam Works Crew"
const HARBOUR := "Harbour Co-operative"
static var _definition: WorldDefinition = null


## The city as data, built on first use.
static func definition() -> WorldDefinition:
	if _definition == null:
		_definition = CityBuilder.build(CityBuilder.CitySpec.new(
        "reykjavik", "rey", "Reykjavik", null,
        [
            CityBuilder.DistrictSpec.new("Harbour Quarter", "coast", true, [ 0, 1, 2 ], "Fish Market Hall", "Old Harbour Breakwater"),
            CityBuilder.DistrictSpec.new("Geothermal Fields", "mountain", false, [ 5, 6, 7 ], "Steam Works", "Boiling Pools"),
            CityBuilder.DistrictSpec.new("Colour Stair Heights", "palace", true, [ 0, 1, 2 ], "Radio Mast Yard", "Colour Stairs"),
            CityBuilder.DistrictSpec.new("Lava Plain", "desert", false, [ 5, 6, 7 ], "Vault Hatch", "Moss Field")
        ],
        [
            CityBuilder.PersonSpec.new("gudrun", "Gudrun", "Fishmonger", HARBOUR, "The catch is thin. The paperwork is thick. Both are lies."),
            CityBuilder.PersonSpec.new("einar", "Einar", "Ferry Captain", HARBOUR, "I run the islands route. Nobody has asked me to stop yet."),
            CityBuilder.PersonSpec.new("sigrun", "Sigrun", "Steam Engineer", STEAM, "The pipes sing when they are about to fail. They are singing."),
            CityBuilder.PersonSpec.new("olaf", "Olaf", "Pool Warden", STEAM, "The water is meant to be hot. It is hotter than it should be."),
            CityBuilder.PersonSpec.new("halla", "Halla", "Radio Technician", HEIGHTS, "I mend masts nobody wants mended. This one they want broken."),
            CityBuilder.PersonSpec.new("bjorn", "Bjorn", "Painter", HEIGHTS, "I repaint the stairs each spring. This year the paint is the only protest."),
            CityBuilder.PersonSpec.new("freya", "Freya", "Surveyor", LAVA, "The ground here is younger than the oldest tree in the world."),
            CityBuilder.PersonSpec.new("magnus", "Magnus", "Moss Farmer", LAVA, "Nothing grows on this plain but patience, and I sell the patience.")
        ],
        [
            CityBuilder.QuestSpec.new(0, 0, "Short Catch", "Find who is skimming the harbour's fish quotas.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Gudrun at the market.", [ "The scale says one thing and the ledger says another.", "Check the cold store at the back." ],
                "Inspect the cold store.", "Field Note", [ "Half the catch is being rerouted to a locked container with no owner." ],
                "Destroy the drones guarding the market yard."),
            CityBuilder.QuestSpec.new(0, 1, "Ferry Fault", "Get the islands ferry running again.", CityBuilder.QuestShape.REPAIR,
                "Meet Einar at the pier.", [ "The engines are fine. The harbour gate is not.", "Reset the gate control before the tide turns." ],
                "Reset the harbour gate control.", "Field Note", [ "The gate swings open and the ferry horn answers across the water." ],
                "Clear the drones on the breakwater."),
            CityBuilder.QuestSpec.new(1, 0, "Singing Pipes", "Stop a pressure fault before it breaks the plant.", CityBuilder.QuestShape.REPAIR,
                "Speak with Sigrun at the Steam Works.", [ "Pipe six is about to let go and take the whole line with it.", "Close the relief valve on the gantry." ],
                "Close the relief valve.", "Field Note", [ "The note drops and the pipes go quiet. A shape moves on the far gantry." ],
                "Destroy the drones on the gantry."),
            CityBuilder.QuestSpec.new(1, 1, "Hot Water", "Find why the pools are hotter than they should be.", CityBuilder.QuestShape.INVESTIGATE,
                "Meet Olaf at the pools.", [ "Somebody is feeding extra heat into the field.", "Look at the pump house on the east side." ],
                "Inspect the pump house.", "Field Note", [ "A tap has been cut into the main steam line and routed to something underground." ],
                "Clear the guard drones at the pump house."),
            CityBuilder.QuestSpec.new(2, 0, "Mast Down", "Repair the radio mast above the stairs.", CityBuilder.QuestShape.REPAIR,
                "Speak with Halla at the mast yard.", [ "They cut the feed at the base. They always cut it at the base.", "Splice it back before the storm rolls in." ],
                "Splice the mast feed.", "Field Note", [ "The mast hums and the whole hill hears the news again." ],
                "Destroy the jammer drones in the yard."),
            CityBuilder.QuestSpec.new(2, 1, "Colour Run", "Carry a message across the rooftops.", CityBuilder.QuestShape.DELIVER,
                "Visit Bjorn at his studio.", [ "Paint a signal on the stairs and the drones read it too.", "So take this note over the roofs instead." ],
                "Carry the note to the far stair.", "Field Note", [ "The note is taken in. Below you, a patrol drone swings its beam up the stairs." ],
                "Drive off the patrol drones."),
            CityBuilder.QuestSpec.new(3, 0, "Under the Lava", "Find out what was installed beneath the plain.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Freya at the survey camp.", [ "The ground sensors read a hollow where there should be rock.", "There is a hatch near the moss. Look inside." ],
                "Inspect the vault hatch.", "Field Note", [ "Below the hatch, a data vault hums, cold and new, plugged into the geothermal line." ],
                "Destroy the drones around the hatch."),
            CityBuilder.QuestSpec.new(3, 1, "Moss Crates", "Move a crate of seed moss to the safe store.", CityBuilder.QuestShape.DELIVER,
                "Meet Magnus at the farm.", [ "The crates have to cross the plain before dark.", "Walk the marker line and keep off the soft ground." ],
                "Carry the crates to the store.", "Field Note", [ "The crates are locked away. Out on the plain, something is keeping pace with you." ],
                "Stop the survey drones on the plain."),
        ],
        "The Colour Stair Loft (Reykjavik Safehouse)", 0,
        "The Steam Works", "infiltration", 1, "res://scenes/gameplay/reykjavik_steam_works.tscn",
        [],
        [ WorldModels.SeaEdge.new(WorldModels.SeaSide.NORTH, 3000) ], {"unlock_after_mission": CityBuilder.final_mission()}))
	return _definition
