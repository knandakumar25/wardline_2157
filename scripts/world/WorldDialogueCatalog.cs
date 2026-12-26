using System.Collections.Generic;

namespace Wardline;

/// <summary>
/// Authored English conversations of the playable slice by objective id, translated at display time.
/// </summary>
public static class WorldDialogueCatalog
{
    private static readonly Dictionary<string, Conversation> Table = new Dictionary<string, Conversation>
    {
        ["obj_ok01_1"] = new Conversation("Sora", ["The market lost power again. Half the lantern stalls are dark and people are scared to stay after sundown.", "The conduit behind the stalls is cracked. Patch it, and watch for the probes that came through the palace wall."]),
        ["obj_ok01_2"] = new Conversation("Field Note", ["The split conduit reseats with a shower of sparks. The lanterns along the row come back one at a time."]),
        ["obj_ok02_1"] = new Conversation("Master Gen", ["They are digging under the old walls, looking for our records so they can erase them properly.", "There is a cipher shrine they opened last night. See what they took. I will keep watch here."]),
        ["obj_ok02_2"] = new Conversation("Field Note", ["The shrine's cipher plate is scored with extraction marks, but the inner register is intact. Then the drones turn back toward Gen."]),
        ["obj_ok03_1"] = new Conversation("Sora", ["Everyone is here. We can afford one project this season, and whichever we pick, the other waits."]),
        ["obj_ok03_2"] = new Conversation("District Council", ["Say which comes first. The district will live with the answer."]),
        ["obj_ok03_3"] = new Conversation("District Council", ["Then it is decided. We will start at first light, and we will remember who stood here."]),
        ["obj_cw01_1"] = new Conversation("Dr. Maya Chen", ["Shelter 04 is out of trauma kits and the courtyard clinic has none at all.", "Take these across. Stay off the open viaduct if you can; Cronos enforcers have started searching carriers."]),
        ["obj_cw01_2"] = new Conversation("Field Note", ["The kits are handed through the courtyard gate. A moment later, boots on the stairs: enforcers followed the delivery."]),
        ["obj_cw02_1"] = new Conversation("Barik", ["Feel that hum? The pillars are shaking themselves apart. Two dampeners have drifted out of alignment.", "Reset both. If they go, this line goes with them, and so does everyone sleeping under it."]),
        ["obj_cw02_2"] = new Conversation("Field Note", ["The first dampener locks back into its seat. The hum drops by half."]),
        ["obj_cw02_3"] = new Conversation("Field Note", ["The second dampener settles. For the first time in weeks, the viaduct is quiet."]),
        ["obj_cw03_1"] = new Conversation("Dr. Maya Chen", ["The wardens are gathered. There is material for one major project, not two."]),
        ["obj_cw03_2"] = new Conversation("Ward Wardens", ["Clinic or workshop. Choose, and we will commit the crews tonight."]),
        ["obj_cw03_3"] = new Conversation("Ward Wardens", ["It is ratified. The crews move at dawn."]),
        ["obj_op_0_1"] = new Conversation("Kaito", ["My old unit's names are still cut into this stone. Someone has been here, scanning it."]),
        ["obj_op_0_3"] = new Conversation("Kaito", ["The datacore still holds our last drill. I remember every step of it. Good."]),
        ["obj_op_2_1"] = new Conversation("Kiana", ["We left a marker here for the ones who never made the coast. It has been tampered with."]),
        ["obj_op_2_3"] = new Conversation("Kiana", ["The telemetry is whole. Their last positions, every one of them. I will carry these home."]),
    };

    /// <summary>The conversation of an objective, falling back to its description so no panel is empty.</summary>
    public static Conversation ForObjective(QuestObjective objective) =>
        Table.TryGetValue(objective.Id, out Conversation talk) ? talk
        : CityRegistry.FindConversation(objective.Id) ?? new Conversation("Field Note", new[] { objective.Description });

    /// <summary>Whether an objective has authored lines.</summary>
    public static bool HasAuthoredLines(string objectiveId) =>
        Table.ContainsKey(objectiveId) || CityRegistry.FindConversation(objectiveId) != null;
}
