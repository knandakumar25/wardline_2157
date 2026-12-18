using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Sydney, 2157: a post-campaign city with no home operative. Place names are real; the buildings, people
/// and events are invented, and no real institution appears. Fights happen at works, depots and gantries only.
/// </summary>
public static class SydneyCity
{
    private const string Bridge = "Bridge Operators", Ferry = "Ferry Guild", Ridge = "Ridge Fire Watch", Docks = "Bay Dock Union";

    /// <summary>The city as data. Opens once the campaign's final mission is cleared, because it has no home operative.</summary>
    public static readonly WorldDefinition Definition = CityBuilder.Build(new CitySpec(
        "sydney", "syd", "Sydney", null,
        new[]
        {
            new DistrictSpec("Harbour Bridge Quarter", "coast", true, new[] { 0, 1, 2 }, "Bridge Control Room", "Ferry Wharf"),
            new DistrictSpec("Western Suburbs", "tower", true, new[] { 0, 1, 2 }, "Transit Depot", "Backyard Pool Row"),
            new DistrictSpec("Blue Mountains Ridge", "forest", false, new[] { 5, 6, 7 }, "Fire Watch Tower", "Sisters Overlook"),
            new DistrictSpec("Botany Bay Docks", "foundry", true, new[] { 2, 3, 4 }, "Container Gantry", "Salt Flats")
        },
        new[]
        {
            new PersonSpec("noelle", "Noelle", "Bridge Operator", Bridge, "Six lanes, one gate, and now a fourth party deciding who crosses."),
            new PersonSpec("kai", "Kai", "Ferry Deckhand", Ferry, "The harbour is the only road they have not learned to close."),
            new PersonSpec("priya", "Priya", "Depot Controller", Bridge, "Trams run on time. That is the problem. Somebody is timing them."),
            new PersonSpec("bruce", "Bruce", "Pool Cleaner", Ferry, "I know every backyard from the air. Every fence and every drone."),
            new PersonSpec("alinta", "Alinta", "Fire Watcher", Ridge, "Smoke on the ridge is never just smoke any more."),
            new PersonSpec("dale", "Dale", "Track Ranger", Ridge, "I walk the ridge trail every dawn. Today the trail walked back."),
            new PersonSpec("sione", "Sione", "Gantry Driver", Docks, "I move boxes for people who do not read the labels."),
            new PersonSpec("tess", "Tess", "Salt Worker", Docks, "The flats look empty. They are not, and neither are the trucks.")
        },
        new[]
        {
            new QuestSpec(0, 0, "Locked Lanes", "Reopen the bridge control room.", QuestShape.Repair,
                "Speak with Noelle at the control room.", new[] { "The lanes froze at dawn and the gate will not reset.", "Reboot the lane controller in the basement." },
                "Reboot the lane controller.", "Field Note", new[] { "The lanes click open one at a time. Above you, a drone sweeps the deck." },
                "Destroy the drones on the bridge deck."),
            new QuestSpec(0, 1, "Wharf Whisper", "Find who is watching the ferry wharf.", QuestShape.Investigate,
                "Meet Kai at the wharf.", new[] { "There is a camera on the pylon that was not there on Monday.", "Take a look at the housing." },
                "Inspect the camera housing.", "Field Note", new[] { "The camera feeds a hidden relay that reports every boarding." },
                "Clear the watcher drones on the wharf."),
            new QuestSpec(1, 0, "Early Tram", "Find why the trams are timed to the second.", QuestShape.Investigate,
                "Speak with Priya at the depot.", new[] { "Every tram arrives the same second and I did not set that.", "Look at the master clock on the gantry." },
                "Inspect the master clock.", "Field Note", new[] { "A broadcast chip has been wired into the clock. Someone is steering the whole line." },
                "Destroy the drones around the depot."),
            new QuestSpec(1, 1, "Pool Row Pickup", "Carry a package between two backyards.", QuestShape.Deliver,
                "Meet Bruce on Pool Row.", new[] { "The fences are the only cover left.", "Take this to the green gate at the end of the row." },
                "Carry the package to the green gate.", "Field Note", new[] { "The package is taken in. A scout drone drops over the fence." },
                "Drive off the scout drones."),
            new QuestSpec(2, 0, "Smoke Signal", "Find who started a signal fire on the ridge.", QuestShape.Investigate,
                "Speak with Alinta at the tower.", new[] { "The smoke is blue and it rises in a straight line.", "Check the burn barrel at the lookout." },
                "Examine the burn barrel.", "Field Note", new[] { "Under the ash is a beacon, still sending a call to the machines down the valley." },
                "Destroy the drones around the lookout."),
            new QuestSpec(2, 1, "Ridge Trail", "Clear a trail for evacuating families.", QuestShape.Repair,
                "Visit Dale at the trailhead.", new[] { "A rockfall has shut the lower trail, and the barrier will not lift.", "Jam the barrier open at the second bend." },
                "Open the trail barrier.", "Field Note", new[] { "The barrier swings up. Down the trail you can hear the drones coming." },
                "Stop the hunter drones on the trail."),
            new QuestSpec(3, 0, "Gantry Seven", "Find what is hidden on the container gantry.", QuestShape.Investigate,
                "Speak with Sione at the gantry.", new[] { "Gantry seven has been locked off and it is not on my schedule.", "Open the access hatch and look." },
                "Inspect the access hatch.", "Field Note", new[] { "Stacked inside are drone cradles, hundreds of them, still warm." },
                "Destroy the drones guarding the gantry."),
            new QuestSpec(3, 1, "Salt Run", "Carry a water sample across the flats.", QuestShape.Deliver,
                "Meet Tess at the salt pans.", new[] { "The sample proves what they are dumping and I need it in the lab by dark.", "Cross the flats on the marker line." },
                "Carry the sample to the lab.", "Field Note", new[] { "The sample is logged. A hauler drone has followed you across the flats." },
                "Stop the hauler drones on the flats."),
        },
        "The Harbour Loft (Sydney Safehouse)", 0,
        "The Botany Terminal", "infiltration", 3, "app://scenes/gameplay/sydney_botany_terminal.scene",
        System.Array.Empty<WorldPoint>(),
        new[] { new SeaEdge(SeaSide.East, 3000) }, UnlockAfterMission: CityBuilder.FinalMission));
}
