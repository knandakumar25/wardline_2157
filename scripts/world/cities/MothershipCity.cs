using System.Collections.Generic;

namespace Wardline;

/// <summary>The Xelthara Mothership, 2157: the late-game place at the end of the Skyport list. It has no home operative and opens once the campaign's final mission is cleared. It is built like a compact city (four decks instead of four districts) so the open-world rules, saves and quests work unchanged. Nobody lives here: its eight "residents" are rebels and captives. Everything is invented. The Xelthara Mothership and the Collective Will come from the campaign's story text.</summary>
public static class MothershipCity
{
    private const string Captives = "Captive Crews";
    private const string Rebels = "Deck Rebels";
    private static WorldDefinition _definition;

    /// <summary>The city as data, built on first use.</summary>
    public static WorldDefinition Definition => _definition ??= CityBuilder.Build(new CitySpec(
        "mothership", "mothership", "Xelthara Mothership", null,
        [
            new DistrictSpec("Docking Bay Deck", "foundry", true, [ 2, 3, 4 ], "Dropship Cradle", "Debris Window"),
            new DistrictSpec("Hydroponics Deck", "forest", false, [ 5, 6, 7 ], "Growth Spire", "Mist Garden"),
            new DistrictSpec("Command Spire Deck", "palace", true, [ 0, 1, 2 ], "Signal Array", "Observation Ring"),
            new DistrictSpec("Singularity Engine Deck", "solar", true, [ 2, 3, 4 ], "Engine Gantry", "Collapse Chamber")
        ],
        [
            new PersonSpec("vessa", "Vessa", "Dock Rebel", Rebels, "I came in as cargo. I stayed because the cargo was people."),
            new PersonSpec("orin", "Orin", "Bay Engineer", Rebels, "The cradles still answer to the old codes. I only have to ask politely."),
            new PersonSpec("tuul", "Tuul", "Garden Tender", Captives, "Nothing here dies on its own. That is the first thing they teach you."),
            new PersonSpec("sael", "Sael", "Seed Thief", Captives, "I took a handful of seeds from the nursery. Count them if you like."),
            new PersonSpec("mirel", "Mirel", "Signal Reader", Rebels, "The Collective does not speak. It hums, and I have learned to listen."),
            new PersonSpec("kaun", "Kaun", "Deck Guide", Rebels, "Follow the blue lights. The red ones lead where nobody comes back."),
            new PersonSpec("hesper", "Hesper", "Engine Technician", Captives, "The core wants to fall in on itself. Somebody keeps persuading it not to."),
            new PersonSpec("dray", "Dray", "Reactor Runner", Captives, "Run when it flickers. That is the whole of my advice.")
        ],
        [
            new QuestSpec(0, 0, "Cradle Codes", "Unlock a dropship cradle for the rebels.", QuestShape.Repair,
                "Speak with Vessa on the bay floor.", [ "The cradles take a code and then lock for a day.", "Reset the cradle controller before the shift changes." ],
                "Reset the cradle controller.", "Field Note", [ "The cradle clamps release with a long metal sigh." ],
                "Destroy the sentry drones in the bay."),
            new QuestSpec(0, 1, "Cold Cargo", "Find out what is sealed inside the cargo stack.", QuestShape.Investigate,
                "Meet Orin at the stacks.", [ "The containers are warm. Cargo should not be warm.", "Look inside the third one." ],
                "Inspect the container.", "Field Note", [ "Rows of dormant drones, waiting for the next landing." ],
                "Clear the guard drones around the stacks."),
            new QuestSpec(1, 0, "Dying Rows", "Restore the water feed in the garden.", QuestShape.Repair,
                "Speak with Tuul at the garden gate.", [ "The feed went dry and the whole row will die by morning.", "Reconnect the pump below the planting beds." ],
                "Reconnect the water pump.", "Field Note", [ "Water runs through the beds and the leaves turn up to meet it." ],
                "Destroy the pest drones in the garden."),
            new QuestSpec(1, 1, "Stolen Seed", "Carry a tin of seeds to the rebel store.", QuestShape.Deliver,
                "Meet Sael in the mist.", [ "These seeds came from home. They cannot stay here.", "Take them to the cold store across the garden." ],
                "Carry the seeds to the cold store.", "Field Note", [ "The tin is locked away. Behind you the mist moves in a way mist should not." ],
                "Stop the hunter drones in the mist."),
            new QuestSpec(2, 0, "The Humming Array", "Find what the signal array is broadcasting.", QuestShape.Investigate,
                "Speak with Mirel at the array.", [ "It is not a message. It is an instruction, repeated forever.", "Read the logger at the base." ],
                "Read the signal logger.", "Field Note", [ "The Collective is telling every machine on the ship to ignore the word stop." ],
                "Destroy the relay drones at the array."),
            new QuestSpec(2, 1, "Blue Lights", "Guide a group of captives through the observation ring.", QuestShape.Deliver,
                "Visit Kaun at the ring.", [ "Follow the blue lights and keep your head down.", "Take the manifest to the far door." ],
                "Carry the manifest to the far door.", "Field Note", [ "The door opens for a moment, long enough for the group to pass." ],
                "Drive off the patrol drones on the ring."),
            new QuestSpec(3, 0, "Persuading the Core", "Steady the engine core before it collapses.", QuestShape.Repair,
                "Speak with Hesper at the gantry.", [ "The containment field is slipping a little every hour.", "Rebalance the field at the control ring." ],
                "Rebalance the containment field.", "Field Note", [ "The hum drops by a whole tone. The core, for now, holds." ],
                "Destroy the guardians at the gantry."),
            new QuestSpec(3, 1, "Flicker Run", "Cross the collapse chamber while the field flickers.", QuestShape.Investigate,
                "Meet Dray at the chamber door.", [ "Run when it dims. Stop when it brightens. That is all there is.", "The record you need is on the far platform." ],
                "Retrieve the record from the platform.", "Field Note", [ "The record shows the Collective Will has been feeding on the core since the day it arrived." ],
                "Defeat the Collective's drones around the core."),
        ],
        "The Rebel Cell (Docking Bay Safehouse)", 0,
        "The Singularity Engine", "infiltration", 3, "res://scenes/prototype3d/operations/mothership_engine_core.tscn",
        [],
        [], UnlockAfterMission: CityBuilder.FinalMission(),
        SecondOperation: new OperationSpec("The Growth Spire Core", "infiltration", 1, "res://scenes/prototype3d/operations/mothership_growth_spire.tscn")));
}
