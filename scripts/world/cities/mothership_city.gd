class_name MothershipCity
extends RefCounted
## The Xelthara Mothership, 2157: the late-game place at the end of the Skyport list. It has no home operative and opens once the campaign's final mission is cleared. It is built like a compact city (four decks instead of four districts) so the open-world rules, saves and quests work unchanged. Nobody lives here: its eight "residents" are rebels and captives. Everything is invented. The Xelthara Mothership and the Collective Will come from the campaign's story text.

const CAPTIVES := "Captive Crews"
const REBELS := "Deck Rebels"
static var _definition: WorldDefinition = null


## The city as data, built on first use.
static func definition() -> WorldDefinition:
	if _definition == null:
		_definition = CityBuilder.build(CityBuilder.CitySpec.new(
        "mothership", "mothership", "Xelthara Mothership", null,
        [
            CityBuilder.DistrictSpec.new("Docking Bay Deck", "foundry", true, [ 2, 3, 4 ], "Dropship Cradle", "Debris Window"),
            CityBuilder.DistrictSpec.new("Hydroponics Deck", "forest", false, [ 5, 6, 7 ], "Growth Spire", "Mist Garden"),
            CityBuilder.DistrictSpec.new("Command Spire Deck", "palace", true, [ 0, 1, 2 ], "Signal Array", "Observation Ring"),
            CityBuilder.DistrictSpec.new("Singularity Engine Deck", "solar", true, [ 2, 3, 4 ], "Engine Gantry", "Collapse Chamber")
        ],
        [
            CityBuilder.PersonSpec.new("vessa", "Vessa", "Dock Rebel", REBELS, "I came in as cargo. I stayed because the cargo was people."),
            CityBuilder.PersonSpec.new("orin", "Orin", "Bay Engineer", REBELS, "The cradles still answer to the old codes. I only have to ask politely."),
            CityBuilder.PersonSpec.new("tuul", "Tuul", "Garden Tender", CAPTIVES, "Nothing here dies on its own. That is the first thing they teach you."),
            CityBuilder.PersonSpec.new("sael", "Sael", "Seed Thief", CAPTIVES, "I took a handful of seeds from the nursery. Count them if you like."),
            CityBuilder.PersonSpec.new("mirel", "Mirel", "Signal Reader", REBELS, "The Collective does not speak. It hums, and I have learned to listen."),
            CityBuilder.PersonSpec.new("kaun", "Kaun", "Deck Guide", REBELS, "Follow the blue lights. The red ones lead where nobody comes back."),
            CityBuilder.PersonSpec.new("hesper", "Hesper", "Engine Technician", CAPTIVES, "The core wants to fall in on itself. Somebody keeps persuading it not to."),
            CityBuilder.PersonSpec.new("dray", "Dray", "Reactor Runner", CAPTIVES, "Run when it flickers. That is the whole of my advice.")
        ],
        [
            CityBuilder.QuestSpec.new(0, 0, "Cradle Codes", "Unlock a dropship cradle for the rebels.", CityBuilder.QuestShape.REPAIR,
                "Speak with Vessa on the bay floor.", [ "The cradles take a code and then lock for a day.", "Reset the cradle controller before the shift changes." ],
                "Reset the cradle controller.", "Field Note", [ "The cradle clamps release with a long metal sigh." ],
                "Destroy the sentry drones in the bay."),
            CityBuilder.QuestSpec.new(0, 1, "Cold Cargo", "Find out what is sealed inside the cargo stack.", CityBuilder.QuestShape.INVESTIGATE,
                "Meet Orin at the stacks.", [ "The containers are warm. Cargo should not be warm.", "Look inside the third one." ],
                "Inspect the container.", "Field Note", [ "Rows of dormant drones, waiting for the next landing." ],
                "Clear the guard drones around the stacks."),
            CityBuilder.QuestSpec.new(1, 0, "Dying Rows", "Restore the water feed in the garden.", CityBuilder.QuestShape.REPAIR,
                "Speak with Tuul at the garden gate.", [ "The feed went dry and the whole row will die by morning.", "Reconnect the pump below the planting beds." ],
                "Reconnect the water pump.", "Field Note", [ "Water runs through the beds and the leaves turn up to meet it." ],
                "Destroy the pest drones in the garden."),
            CityBuilder.QuestSpec.new(1, 1, "Stolen Seed", "Carry a tin of seeds to the rebel store.", CityBuilder.QuestShape.DELIVER,
                "Meet Sael in the mist.", [ "These seeds came from home. They cannot stay here.", "Take them to the cold store across the garden." ],
                "Carry the seeds to the cold store.", "Field Note", [ "The tin is locked away. Behind you the mist moves in a way mist should not." ],
                "Stop the hunter drones in the mist."),
            CityBuilder.QuestSpec.new(2, 0, "The Humming Array", "Find what the signal array is broadcasting.", CityBuilder.QuestShape.INVESTIGATE,
                "Speak with Mirel at the array.", [ "It is not a message. It is an instruction, repeated forever.", "Read the logger at the base." ],
                "Read the signal logger.", "Field Note", [ "The Collective is telling every machine on the ship to ignore the word stop." ],
                "Destroy the relay drones at the array."),
            CityBuilder.QuestSpec.new(2, 1, "Blue Lights", "Guide a group of captives through the observation ring.", CityBuilder.QuestShape.DELIVER,
                "Visit Kaun at the ring.", [ "Follow the blue lights and keep your head down.", "Take the manifest to the far door." ],
                "Carry the manifest to the far door.", "Field Note", [ "The door opens for a moment, long enough for the group to pass." ],
                "Drive off the patrol drones on the ring."),
            CityBuilder.QuestSpec.new(3, 0, "Persuading the Core", "Steady the engine core before it collapses.", CityBuilder.QuestShape.REPAIR,
                "Speak with Hesper at the gantry.", [ "The containment field is slipping a little every hour.", "Rebalance the field at the control ring." ],
                "Rebalance the containment field.", "Field Note", [ "The hum drops by a whole tone. The core, for now, holds." ],
                "Destroy the guardians at the gantry."),
            CityBuilder.QuestSpec.new(3, 1, "Flicker Run", "Cross the collapse chamber while the field flickers.", CityBuilder.QuestShape.INVESTIGATE,
                "Meet Dray at the chamber door.", [ "Run when it dims. Stop when it brightens. That is all there is.", "The record you need is on the far platform." ],
                "Retrieve the record from the platform.", "Field Note", [ "The record shows the Collective Will has been feeding on the core since the day it arrived." ],
                "Defeat the Collective's drones around the core."),
        ],
        "The Rebel Cell (Docking Bay Safehouse)", 0,
        "The Singularity Engine", "infiltration", 3, "res://scenes/gameplay/mothership_engine_core.tscn",
        [],
        [], {"unlock_after_mission": CityBuilder.final_mission(),
        "second_operation": CityBuilder.OperationSpec.new("The Growth Spire Core", "infiltration", 1, "res://scenes/gameplay/mothership_growth_spire.tscn")}))
	return _definition
