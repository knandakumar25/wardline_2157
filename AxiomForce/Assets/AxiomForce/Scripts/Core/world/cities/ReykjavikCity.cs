using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Reykjavik, 2157: a post-campaign city with no home operative. Place names are real; the buildings, people
/// and events are invented, and no real institution appears. Fights happen at works, masts and depots only.
/// </summary>
public static class ReykjavikCity
{
    private const string Harbour = "Harbour Co-operative", Steam = "Steam Works Crew", Heights = "Colour Stair Residents", Lava = "Lava Plain Surveyors";

    /// <summary>The city as data. Opens once the campaign's final mission is cleared, because it has no home operative.</summary>
    public static readonly WorldDefinition Definition = CityBuilder.Build(new CitySpec(
        "reykjavik", "rey", "Reykjavik", null,
        new[]
        {
            new DistrictSpec("Harbour Quarter", "coast", true, new[] { 0, 1, 2 }, "Fish Market Hall", "Old Harbour Breakwater"),
            new DistrictSpec("Geothermal Fields", "mountain", false, new[] { 5, 6, 7 }, "Steam Works", "Boiling Pools"),
            new DistrictSpec("Colour Stair Heights", "palace", true, new[] { 0, 1, 2 }, "Radio Mast Yard", "Colour Stairs"),
            new DistrictSpec("Lava Plain", "desert", false, new[] { 5, 6, 7 }, "Vault Hatch", "Moss Field")
        },
        new[]
        {
            new PersonSpec("gudrun", "Gudrun", "Fishmonger", Harbour, "The catch is thin. The paperwork is thick. Both are lies."),
            new PersonSpec("einar", "Einar", "Ferry Captain", Harbour, "I run the islands route. Nobody has asked me to stop yet."),
            new PersonSpec("sigrun", "Sigrun", "Steam Engineer", Steam, "The pipes sing when they are about to fail. They are singing."),
            new PersonSpec("olaf", "Olaf", "Pool Warden", Steam, "The water is meant to be hot. It is hotter than it should be."),
            new PersonSpec("halla", "Halla", "Radio Technician", Heights, "I mend masts nobody wants mended. This one they want broken."),
            new PersonSpec("bjorn", "Bjorn", "Painter", Heights, "I repaint the stairs each spring. This year the paint is the only protest."),
            new PersonSpec("freya", "Freya", "Surveyor", Lava, "The ground here is younger than the oldest tree in the world."),
            new PersonSpec("magnus", "Magnus", "Moss Farmer", Lava, "Nothing grows on this plain but patience, and I sell the patience.")
        },
        new[]
        {
            new QuestSpec(0, 0, "Short Catch", "Find who is skimming the harbour's fish quotas.", QuestShape.Investigate,
                "Speak with Gudrun at the market.", new[] { "The scale says one thing and the ledger says another.", "Check the cold store at the back." },
                "Inspect the cold store.", "Field Note", new[] { "Half the catch is being rerouted to a locked container with no owner." },
                "Destroy the drones guarding the market yard."),
            new QuestSpec(0, 1, "Ferry Fault", "Get the islands ferry running again.", QuestShape.Repair,
                "Meet Einar at the pier.", new[] { "The engines are fine. The harbour gate is not.", "Reset the gate control before the tide turns." },
                "Reset the harbour gate control.", "Field Note", new[] { "The gate swings open and the ferry horn answers across the water." },
                "Clear the drones on the breakwater."),
            new QuestSpec(1, 0, "Singing Pipes", "Stop a pressure fault before it breaks the plant.", QuestShape.Repair,
                "Speak with Sigrun at the Steam Works.", new[] { "Pipe six is about to let go and take the whole line with it.", "Close the relief valve on the gantry." },
                "Close the relief valve.", "Field Note", new[] { "The note drops and the pipes go quiet. A shape moves on the far gantry." },
                "Destroy the drones on the gantry."),
            new QuestSpec(1, 1, "Hot Water", "Find why the pools are hotter than they should be.", QuestShape.Investigate,
                "Meet Olaf at the pools.", new[] { "Somebody is feeding extra heat into the field.", "Look at the pump house on the east side." },
                "Inspect the pump house.", "Field Note", new[] { "A tap has been cut into the main steam line and routed to something underground." },
                "Clear the guard drones at the pump house."),
            new QuestSpec(2, 0, "Mast Down", "Repair the radio mast above the stairs.", QuestShape.Repair,
                "Speak with Halla at the mast yard.", new[] { "They cut the feed at the base. They always cut it at the base.", "Splice it back before the storm rolls in." },
                "Splice the mast feed.", "Field Note", new[] { "The mast hums and the whole hill hears the news again." },
                "Destroy the jammer drones in the yard."),
            new QuestSpec(2, 1, "Colour Run", "Carry a message across the rooftops.", QuestShape.Deliver,
                "Visit Bjorn at his studio.", new[] { "Paint a signal on the stairs and the drones read it too.", "So take this note over the roofs instead." },
                "Carry the note to the far stair.", "Field Note", new[] { "The note is taken in. Below you, a patrol drone swings its beam up the stairs." },
                "Drive off the patrol drones."),
            new QuestSpec(3, 0, "Under the Lava", "Find out what was installed beneath the plain.", QuestShape.Investigate,
                "Speak with Freya at the survey camp.", new[] { "The ground sensors read a hollow where there should be rock.", "There is a hatch near the moss. Look inside." },
                "Inspect the vault hatch.", "Field Note", new[] { "Below the hatch, a data vault hums, cold and new, plugged into the geothermal line." },
                "Destroy the drones around the hatch."),
            new QuestSpec(3, 1, "Moss Crates", "Move a crate of seed moss to the safe store.", QuestShape.Deliver,
                "Meet Magnus at the farm.", new[] { "The crates have to cross the plain before dark.", "Walk the marker line and keep off the soft ground." },
                "Carry the crates to the store.", "Field Note", new[] { "The crates are locked away. Out on the plain, something is keeping pace with you." },
                "Stop the survey drones on the plain."),
        },
        "The Colour Stair Loft (Reykjavik Safehouse)", 0,
        "The Steam Works", "infiltration", 1, "app://scenes/gameplay/reykjavik_steam_works.scene",
        System.Array.Empty<WorldPoint>(),
        new[] { new SeaEdge(SeaSide.North, 3000) }, UnlockAfterMission: CityBuilder.FinalMission));
}
