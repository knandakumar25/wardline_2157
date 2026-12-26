using System;
using System.Collections.Generic;
using System.Linq;

namespace Wardline;

/// <summary>One quest step the player can act on now.</summary>
public sealed record QuestAction(QuestDefinition Quest, int ObjectiveIndex, QuestObjective Objective);

/// <summary>
/// Engine-free rules of the playable quest slice (Little Tokyo and Concrete Wards). Other Los Angeles
/// quests remain catalog data and are never offered.
/// </summary>
public static class WorldQuestRules
{
    /// <summary>The Los Angeles quests with complete runtime support.</summary>
    public static readonly IReadOnlySet<string> PlayableQuestIds = new HashSet<string>
    {
        "quest_ok_01", "quest_ok_02", "quest_ok_03", "quest_cw_01", "quest_cw_02", "quest_cw_03",
        "quest_op_shogun", "quest_op_oceanus",
    };

    private static List<QuestDefinition> _playable;

    /// <summary>Slice quests in catalog order.</summary>
    public static IReadOnlyList<QuestDefinition> PlayableQuests =>
        _playable ??= WorldContentCatalog.Quests.Where(q => PlayableQuestIds.Contains(q.Id)).ToList();

    /// <summary>Whether a quest belongs to another city; those are always playable.</summary>
    private static bool IsCityQuest(string id) =>
        CityRegistry.All.Any(city => city != WorldCatalog.Definition && city.Content.Quests.Any(q => q.Id == id));

    /// <summary>The quests of the city this save belongs to.</summary>
    public static IReadOnlyList<QuestDefinition> QuestsFor(WorldSave state) =>
        (CityRegistry.ForIdentity(state.World) ?? WorldCatalog.Definition).Content.Quests;

    /// <summary>Whether the world clock is in its daytime half.</summary>
    public static bool IsDay(double worldMinutes) => worldMinutes % 48.0 < 24.0;

    /// <summary>
    /// Whether a quest may be offered. Progress is the highest unlocked mission; a required operative
    /// must be recruited.
    /// </summary>
    public static bool IsAvailable(QuestDefinition quest, WorldSave state, int progress, Func<string, bool> isRecruited)
    {
        if (!PlayableQuestIds.Contains(quest.Id) && !IsCityQuest(quest.Id))
            return false;
        if (state.CompletedQuests.ContainsKey(quest.Id) || progress <= quest.MinCampaignMission)
            return false;
        if (quest.PrerequisiteQuestId.Length > 0 && !state.CompletedQuests.ContainsKey(quest.PrerequisiteQuestId))
            return false;
        return quest.RequiredOperative.Length == 0 || isRecruited(quest.RequiredOperative);
    }

    /// <summary>The current step of a quest, or null when its steps are used up.</summary>
    public static QuestAction Current(QuestDefinition quest, WorldSave state)
    {
        int index = state.ActiveQuests.TryGetValue(quest.Id, out var value) ? value.AsInt32() : 0;
        return index >= 0 && index < quest.Objectives.Count ? new QuestAction(quest, index, quest.Objectives[index]) : null;
    }

    /// <summary>Where an objective is now; a resident target follows its schedule.</summary>
    public static WorldPoint ObjectivePoint(QuestObjective objective, bool day)
    {
        NamedResident resident = objective.TargetEntityId.Length > 0 ? CityRegistry.FindResident(objective.TargetEntityId) : null;
        if (resident == null)
            return objective.TargetLocation;
        return day ? resident.DayLocation : resident.EveningLocation;
    }

    /// <summary>The first non-combat step that can be completed by interacting here.</summary>
    public static QuestAction FindInteractable(WorldSave state, WorldPoint point, int progress, bool day,
        string activeOperative, Func<string, bool> isRecruited) =>
        Candidates(state, progress, activeOperative, isRecruited).FirstOrDefault(action =>
            action.Objective.Type != ObjectiveType.DefeatHostiles
            && ObjectivePoint(action.Objective, day).Distance(point) <= action.Objective.InteractionRadius);

    /// <summary>A combat step whose encounter should start because the player is within range.</summary>
    public static QuestAction FindCombat(WorldSave state, WorldPoint point, int progress, string activeOperative,
        Func<string, bool> isRecruited, double range = 40.0) =>
        Candidates(state, progress, activeOperative, isRecruited).FirstOrDefault(action =>
            action.Objective.Type == ObjectiveType.DefeatHostiles && action.Objective.TargetLocation.Distance(point) <= range);

    /// <summary>The quest shown on the HUD: the preferred one if open, otherwise the first available.</summary>
    public static QuestAction Tracked(WorldSave state, string preferredQuestId, int progress, Func<string, bool> isRecruited)
    {
        var open = QuestsFor(state).Where(q => IsAvailable(q, state, progress, isRecruited)).ToList();
        if (open.Count == 0)
            return null;
        return Current(open.FirstOrDefault(q => q.Id == preferredQuestId) ?? open[0], state);
    }

    /// <summary>The current step of each available quest the active operative may attempt.</summary>
    private static IEnumerable<QuestAction> Candidates(WorldSave state, int progress, string activeOperative,
        Func<string, bool> isRecruited)
    {
        foreach (QuestDefinition quest in QuestsFor(state))
        {
            if (!IsAvailable(quest, state, progress, isRecruited))
                continue;
            if (quest.RequiredOperative.Length > 0 && quest.RequiredOperative != activeOperative)
                continue;
            QuestAction action = Current(quest, state);
            if (action != null)
                yield return action;
        }
    }
}
