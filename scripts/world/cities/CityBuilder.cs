using System;
using System.Collections.Generic;
using System.Linq;

namespace Wardline;

/// <summary>The middle step of a quest. Vote replaces the fight with a saved decision.</summary>
public enum QuestShape { Repair, Investigate, Deliver, Vote }

/// <summary>A district of a compact city: name, ground, whether built up, art modules and two landmarks.</summary>
public sealed record DistrictSpec(string Name, string Biome, bool Urban, IReadOnlyList<int> PropKinds, string Building, string Scenic);

/// <summary>A resident. Person N lives in district N/2, on alternating sides of its hub.</summary>
public sealed record PersonSpec(string Key, string Name, string Title, string Faction, string Greeting);

/// <summary>
/// One quest as story only; <see cref="CityBuilder"/> places it. Slot 1 requires slot 0 of its district.
/// </summary>
public sealed record QuestSpec(int District, int Slot, string Title, string Summary, QuestShape Shape,
    string TalkGoal, IReadOnlyList<string> TalkLines, string StepGoal, string StepSpeaker,
    IReadOnlyList<string> StepLines, string FinalGoal, IReadOnlyList<string> VoteClosingLines = null,
    IReadOnlyList<QuestBranchChoice> Choices = null, bool ForCityOperative = false);

/// <summary>A second replayable operation of a city.</summary>
public sealed record OperationSpec(string Name, string Family, int District, string Scene);

/// <summary>Everything that differs between compact cities. A null or "" operative means none.</summary>
public sealed record CitySpec(string Id, string Prefix, string DisplayName, string Operative,
    IReadOnlyList<DistrictSpec> Districts, IReadOnlyList<PersonSpec> People, IReadOnlyList<QuestSpec> Quests,
    string SafehouseName, int SkyportDistrict, string OperationName, string OperationFamily, int OperationDistrict,
    string OperationScene, IReadOnlyList<WorldPoint> River, IReadOnlyList<SeaEdge> Sea,
    int UnlockAfterMission = 0, OperationSpec SecondOperation = null);

/// <summary>
/// Turns a <see cref="CitySpec"/> into a playable city with the same layout everywhere: four 16 km
/// districts around hubs, each hub's people and fights within a short walk and kept clear of props.
/// </summary>
public static class CityBuilder
{
    /// <summary>The central station of each district, in region order.</summary>
    public static readonly int[] HubStations = { 5, 6, 9, 10 };

    private static Station[] _stations;

    /// <summary>
    /// The square of a compact city the player can reach, metres: 10 × 10 km holding all four district
    /// hubs and everything placed around them. The rest of the 32 km surface is fenced off.
    /// </summary>
    public const int PlayMin = 11000, PlayMax = 21000;

    /// <summary>The late-game places unlock when the last mission is cleared.</summary>
    public static int FinalMission() => LevelCatalog.Count;

    /// <summary>The sixteen stations of a compact city.</summary>
    public static IReadOnlyList<Station> Stations => _stations ??= Enumerable.Range(0, 16)
        .Select(i => new Station(i, new WorldPoint(4000 + (i % 4) * 8000, 4000 + (i / 4) * 8000))).ToArray();

    /// <summary>Two landmarks at each hub along the road, built sites even and scenic odd.</summary>
    public static IReadOnlyList<Landmark> Landmarks(params string[] names) => names.Select((name, i) =>
    {
        WorldPoint hub = Stations[HubStations[i / 2]].Position;
        return new Landmark(i, name, i % 2 == 0 ? "architecture" : "scenic", hub.WithX(hub.X + (i % 2 + 1) * 128));
    }).ToArray();

    /// <summary>A city's open places together with the ground its venues stand on.</summary>
    public static IReadOnlyList<WorldPoint> ClearAreas(string city, CityContent content) =>
        ClearAreas(content).Concat(VenueCatalog.In(city).SelectMany(venue => venue.Ground)).ToArray();

    /// <summary>Everywhere the player must be able to stand, without duplicates.</summary>
    public static IReadOnlyList<WorldPoint> ClearAreas(CityContent content) =>
        content.Quests.SelectMany(q => q.Objectives).Select(o => o.TargetLocation)
            .Concat(content.Residents.SelectMany(r => new[] { r.DayLocation, r.EveningLocation }))
            .Concat(content.Interiors.Select(i => i.EntranceLocation))
            .Concat(content.Operations.Select(o => o.TerminalLocation))
            .Distinct().ToList();

    /// <summary>Builds the definition; content is created on first use.</summary>
    public static WorldDefinition Build(CitySpec spec) => new(() => Content(spec), content => ClearAreas(spec.Id, content))
    {
        Id = spec.Id,
        Identity = $"{spec.Id}-2157-v1",
        DisplayName = spec.DisplayName,
        MapTitle = $"{spec.DisplayName} 2157 · 10 × 10 km",
        Size = 32000,
        PlayMin = PlayMin,
        PlayMax = PlayMax,
        RegionColumns = 2,
        RegionSize = 16000,
        Regions = spec.Districts.Select((d, i) => new Region(i, d.Name, d.Biome)).ToArray(),
        UrbanRegionIds = spec.Districts.Select((d, i) => (d, i)).Where(x => x.d.Urban).Select(x => x.i).ToHashSet(),
        Stations = Stations,
        Landmarks = Landmarks(spec.Districts.SelectMany(d => new[] { d.Building, d.Scenic }).ToArray()),
        River = spec.River,
        RiverHalfWidth = 70.0,
        SeaEdges = spec.Sea,
        // High hash bits, because the low ones already set each prop's position.
        PropKind = (region, _, hash) =>
        {
            IReadOnlyList<int> kinds = spec.Districts[region].PropKinds;
            return kinds[(int)((hash >> 8) % kinds.Count)];
        },
        ArtFolder = $"res://assets/world/{spec.Id}/",
        Skyport = HubPoint(spec.SkyportDistrict, 0.0, 60.0),
        UnlockOperative = spec.Operative ?? "",
        UnlockAfterMission = spec.UnlockAfterMission,
    };

    /// <summary>A point relative to a district's hub.</summary>
    private static WorldPoint HubPoint(int district, double dx, double dy)
    {
        WorldPoint hub = Stations[HubStations[district]].Position;
        return new WorldPoint(hub.X + dx, hub.Y + dy);
    }

    /// <summary>An offset from the hub; northern districts flip Y so people stay on their half.</summary>
    private static WorldPoint Near(int district, double dx, double dy) => HubPoint(district, dx, district < 2 ? -dy : dy);

    /// <summary>Where person i stands by day.</summary>
    private static WorldPoint PersonAt(int i) => Near(i / 2, i % 2 == 0 ? 130.0 : -140.0, 110.0);

    /// <summary>Generates ids and positions for the people, quests and conversations.</summary>
    private static CityContent Content(CitySpec spec)
    {
        string p = spec.Prefix;
        var talks = new Dictionary<string, Conversation>();
        var residents = spec.People.Select((who, i) => new NamedResident($"{p}npc_{who.Key}", who.Name, who.Title, who.Faction,
            i / 2, $"{spec.Id}_hub_{i / 2}", PersonAt(i), Near(i / 2, i % 2 == 0 ? 100.0 : -110.0, 90.0), who.Greeting,
            $"dialog_{p}npc_{who.Key}")).ToList();

        var quests = new List<QuestDefinition>();
        foreach (QuestSpec q in spec.Quests)
        {
            int person = q.District * 2 + q.Slot;
            int side = q.Slot == 0 ? 1 : -1;
            string StepId(int step) => $"{p}obj_{q.District}{q.Slot}_{step}";
            WorldPoint stepAt = Near(q.District, side * 190.0, 150.0);
            WorldPoint fightAt = Near(q.District, side * 340.0, 260.0);
            var talk = new QuestObjective(StepId(1), q.TalkGoal, ObjectiveType.Interact, PersonAt(person), 14.0,
                $"{p}npc_{spec.People[person].Key}");
            talks[StepId(1)] = new Conversation(spec.People[person].Name, q.TalkLines);
            talks[StepId(2)] = new Conversation(q.StepSpeaker, q.StepLines);
            QuestObjective[] steps;
            if (q.Shape == QuestShape.Vote)
            {
                talks[StepId(3)] = new Conversation(q.StepSpeaker, q.VoteClosingLines ?? Array.Empty<string>());
                steps = new[]
                {
                    talk,
                    new QuestObjective(StepId(2), q.StepGoal, ObjectiveType.MakeConsequentialChoice, stepAt, 14.0),
                    new QuestObjective(StepId(3), q.FinalGoal, ObjectiveType.Interact, stepAt, 14.0),
                };
            }
            else
            {
                ObjectiveType type = q.Shape switch
                {
                    QuestShape.Repair => ObjectiveType.RepairConduit,
                    QuestShape.Deliver => ObjectiveType.DeliverPayload,
                    _ => ObjectiveType.Investigate,
                };
                steps = new[]
                {
                    talk,
                    new QuestObjective(StepId(2), q.StepGoal, type, stepAt, 12.0),
                    new QuestObjective(StepId(3), q.FinalGoal, ObjectiveType.DefeatHostiles, fightAt, 20.0),
                };
            }
            QuestReward reward = q.ForCityOperative ? new QuestReward(200, 200)
                : q.Slot == 0 ? new QuestReward(110, 150) : new QuestReward(170, 240);
            quests.Add(new QuestDefinition($"{p}q_{q.District}_{q.Slot}", q.Title, q.Summary, q.District,
                q.ForCityOperative ? QuestCategory.Operative : QuestCategory.District, 1,
                q.Slot == 1 ? $"{p}q_{q.District}_0" : "", q.ForCityOperative ? spec.Operative ?? "" : "",
                steps, q.Choices ?? Array.Empty<QuestBranchChoice>(), reward));
        }

        string safehouse = $"safehouse_{spec.Id}";
        return new CityContent(quests, residents,
            new[]
            {
                new InteriorDefinition(safehouse, spec.SafehouseName, $"{spec.Id}_hub_{spec.SkyportDistrict}",
                    HubPoint(spec.SkyportDistrict, 25.0, 15.0), "safehouse", new[] { "rest_heal", "squad_briefing" }),
            },
            new HashSet<string> { safehouse }, Operations(spec), talks);
    }

    /// <summary>The city's operations: op_{city} and, when given, op_{city}_2 at another hub.</summary>
    private static List<SideOperationDefinition> Operations(CitySpec spec)
    {
        var list = new List<SideOperationDefinition>
        {
            new($"op_{spec.Id}", spec.OperationName, spec.OperationFamily, spec.OperationDistrict,
                HubPoint(spec.OperationDistrict, 0.0, 60.0), spec.OperationScene, 250, 60),
        };
        OperationSpec second = spec.SecondOperation;
        if (second != null)
        {
            list.Add(new($"op_{spec.Id}_2", second.Name, second.Family, second.District,
                HubPoint(second.District, 0.0, 60.0), second.Scene, 250, 60));
        }
        return list;
    }
}
