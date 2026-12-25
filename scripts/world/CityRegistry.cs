using System;
using System.Collections.Generic;
using System.Linq;

namespace Wardline;

/// <summary>A side operation and the city that owns it.</summary>
public sealed record CityOperation(WorldDefinition City, SideOperationDefinition Operation);

/// <summary>Finds cities and their authored content. Ids are global, so a save can name them directly.</summary>
public static class CityRegistry
{
    private static WorldDefinition[] _all;

    /// <summary>Every open world, Los Angeles first.</summary>
    public static IReadOnlyList<WorldDefinition> All => _all ??= new[]
    {
        WorldCatalog.Definition, KyotoCity.Definition, MumbaiCity.Definition, HonoluluCity.Definition,
        DubaiCity.Definition, LuandaCity.Definition, BeirutCity.Definition, RioCity.Definition,
        ReykjavikCity.Definition, SydneyCity.Definition, MothershipCity.Definition,
    };

    /// <summary>
    /// Whether a city can be flown to: after its unlock mission, or once its home operative is on the
    /// squad, or always when it has neither. Never gates the campaign.
    /// </summary>
    public static bool IsOpen(WorldDefinition city, Func<string, bool> isRecruited, int missionsCleared = 0)
    {
        if (city.UnlockAfterMission > 0)
            return missionsCleared >= city.UnlockAfterMission;
        return city.UnlockOperative.Length == 0 || isRecruited(city.UnlockOperative);
    }

    /// <summary>A city's written conversation for an objective, or null.</summary>
    public static Conversation FindConversation(string objectiveId)
    {
        foreach (WorldDefinition city in All)
        {
            if (city.Content.Conversations != null && city.Content.Conversations.TryGetValue(objectiveId, out Conversation talk))
                return talk;
        }
        return null;
    }

    /// <summary>A city by short key, or null.</summary>
    public static WorldDefinition ById(string id) => All.FirstOrDefault(city => city.Id == id);

    /// <summary>The city of a save identity; legacy "neo-kyoto-v1" records are Los Angeles.</summary>
    public static WorldDefinition ForIdentity(string identity) =>
        identity == WorldCatalog.LegacyIdentity ? WorldCatalog.Definition : All.FirstOrDefault(city => city.Identity == identity);

    /// <summary>Whether a save identity is Los Angeles, including its legacy name.</summary>
    public static bool IsLosAngeles(string identity) =>
        identity is WorldCatalog.Identity or WorldCatalog.LegacyIdentity;

    /// <summary>A quest in any city, including Los Angeles quests not playable yet.</summary>
    public static QuestDefinition FindQuest(string id) =>
        WorldContentCatalog.Quests.FirstOrDefault(q => q.Id == id)
        ?? All.SelectMany(city => city.Content.Quests).FirstOrDefault(q => q.Id == id);

    /// <summary>The city that owns a quest; quests outside the city lists are Los Angeles.</summary>
    public static WorldDefinition CityOfQuest(string questId) =>
        All.FirstOrDefault(city => city != WorldCatalog.Definition && city.Content.Quests.Any(q => q.Id == questId))
        ?? WorldCatalog.Definition;

    /// <summary>A resident in any city, or null.</summary>
    public static NamedResident FindResident(string id) =>
        WorldContentCatalog.Residents.FirstOrDefault(r => r.Id == id)
        ?? All.SelectMany(city => city.Content.Residents).FirstOrDefault(r => r.Id == id);

    /// <summary>A playable city operation and its city, or null.</summary>
    public static CityOperation FindOperation(string id) =>
        All.SelectMany(city => city.Content.Operations.Select(o => new CityOperation(city, o)))
            .FirstOrDefault(found => found.Operation.Id == id);
}
