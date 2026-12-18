using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Rio de Janeiro, 2157: a post-campaign city with no home operative. Place names are real; the buildings, people
/// and events are invented, and no real institution appears. Fights happen at works, yards and masts only.
/// </summary>
public static class RioCity
{
    private const string Grid = "Hillside Grid Cooperative", Dockers = "Port Workers' Union", Rangers = "Forest Rangers", Surf = "Beach Radio Collective";

    /// <summary>The city as data. Opens once the campaign's final mission is cleared, because it has no home operative.</summary>
    public static readonly WorldDefinition Definition = CityBuilder.Build(new CitySpec(
        "rio", "rio", "Rio de Janeiro", null,
        new[]
        {
            new DistrictSpec("Favela Heights", "highland", true, new[] { 0, 1, 2 }, "Cable Car Terrace", "Sugarloaf Lookout"),
            new DistrictSpec("Guanabara Port", "foundry", true, new[] { 2, 3, 4 }, "Container Crane Row", "Fishing Pier"),
            new DistrictSpec("Tijuca Forest", "forest", false, new[] { 5, 6, 7 }, "Relay Canopy", "Waterfall Trail"),
            new DistrictSpec("Copacabana Strip", "coast", true, new[] { 0, 1, 2 }, "Broadcast Mast", "Wave Wall")
        },
        new[]
        {
            new PersonSpec("dona_lucia", "Lucia", "Grid Keeper", Grid, "Every house on this hill pays in favours, and the favours keep the lights on."),
            new PersonSpec("tiago", "Tiago", "Cable Car Mechanic", Grid, "The cars run when I say. The occupation says otherwise. I ignore them."),
            new PersonSpec("marcos", "Marcos", "Stevedore Leader", Dockers, "They count boxes. We count who is missing from the shift."),
            new PersonSpec("ines", "Ines", "Harbour Pilot", Dockers, "Fog comes in from the bay and the drones can't see. I can."),
            new PersonSpec("raul", "Raul", "Forest Ranger", Rangers, "Something is humming in the canopy that is not a bird."),
            new PersonSpec("beatriz", "Beatriz", "Seed Keeper", Rangers, "I keep the old seeds in a tin. The machines would not know what to do with them."),
            new PersonSpec("caio", "Caio", "Radio Host", Surf, "I read the tides and the troop movements. People listen to both."),
            new PersonSpec("marina", "Marina", "Lifeguard", Surf, "Nobody swims after dark now, so I watch the wall instead.")
        },
        new[]
        {
            new QuestSpec(0, 0, "Dark Terraces", "Bring back the power to the hillside terraces.", QuestShape.Repair,
                "Speak with Lucia at the terrace.", new[] { "The terraces went dark at the same minute last night.", "Reset the junction box on the stairs and they will answer again." },
                "Reset the terrace junction box.", "Field Note", new[] { "One window, then a hundred, flicker back on up the hill." },
                "Destroy the drones on the stairs."),
            new QuestSpec(0, 1, "Silent Cars", "Find why the cable cars stopped on the upper line.", QuestShape.Investigate,
                "Meet Tiago at the cable terminal.", new[] { "Cars two and five are stuck over the drop. Nothing wrong with the cable.", "Look at the drive room. Quietly." },
                "Inspect the drive room.", "Field Note", new[] { "A foreign controller is clamped to the drive. It was fitted by someone with a key." },
                "Clear the guard drones around the terminal."),
            new QuestSpec(1, 0, "Wrong Manifest", "Check a container the port says is empty.", QuestShape.Investigate,
                "Speak with Marcos at crane row.", new[] { "The paper says empty and the crane says forty tonnes.", "Open it before the inspectors arrive." },
                "Inspect the container.", "Field Note", new[] { "Stacked inside are sealed ration crates stamped for a place that does not exist." },
                "Destroy the drones in the container yard."),
            new QuestSpec(1, 1, "Fog Run", "Carry a pilot's chart across the bay in the fog.", QuestShape.Deliver,
                "Meet Ines at the pier.", new[] { "The harbour channel moved after the last storm and the official charts are wrong.", "Take mine to the far quay. Do not stop for anyone." },
                "Carry the chart to the far quay.", "Field Note", new[] { "The chart is handed over. Behind you, a patrol drone turns its light on the water." },
                "Drive off the patrol drones at the quay."),
            new QuestSpec(2, 0, "The Humming Tree", "Find the source of a hum in the canopy.", QuestShape.Investigate,
                "Speak with Raul at the ranger post.", new[] { "It started on the third night and it never stops.", "Climb to the relay. I will cover you." },
                "Examine the relay in the canopy.", "Field Note", new[] { "A broadcast relay is strapped to the trunk, tuned to wake every dormant drone in the forest." },
                "Destroy the drones around the relay."),
            new QuestSpec(2, 1, "Seed Tin", "Move the last seed store to safety.", QuestShape.Deliver,
                "Visit Beatriz at the nursery.", new[] { "They would burn it for being unlisted. It is only seeds.", "Take the tin down the waterfall trail to the research hut." },
                "Carry the seed tin to the hut.", "Field Note", new[] { "The tin is shut inside a sealed cabinet. Something heavy is following along the trail." },
                "Stop the hunter drones on the trail."),
            new QuestSpec(3, 0, "Dead Air", "Restore the beach radio mast.", QuestShape.Repair,
                "Speak with Caio at the studio.", new[] { "The mast went quiet and half the strip thinks the war is over.", "Reconnect the feed at the base of the mast." },
                "Reconnect the mast feed.", "Field Note", new[] { "The first thing the mast carries is a song, and then every voice on the strip." },
                "Destroy the jammer drones at the mast."),
            new QuestSpec(3, 1, "Wave Wall Watch", "Find who has been tampering with the sea wall gates.", QuestShape.Investigate,
                "Meet Marina at the lifeguard tower.", new[] { "The gates open at night and nobody signed for it.", "Check the control box at the south end." },
                "Inspect the gate control box.", "Field Note", new[] { "A remote switch is wired into the box. The gates are being used as a way in." },
                "Clear the drones on the wall."),
        },
        "The Lifeguard Tower (Copacabana Safehouse)", 1,
        "The Cable Car Station", "infiltration", 0, "app://scenes/gameplay/rio_cable_station.scene",
        System.Array.Empty<WorldPoint>(),
        new[] { new SeaEdge(SeaSide.South, 3000) }, UnlockAfterMission: CityBuilder.FinalMission));
}
