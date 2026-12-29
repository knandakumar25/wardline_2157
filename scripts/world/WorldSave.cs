using System;
using System.Linq;
using Godot;
using Dict = Godot.Collections.Dictionary;

namespace Wardline;

/// <summary>
/// Versioned exploration snapshot, stored as a document of a save slot. Treat as a value and use
/// <see cref="Copy"/> before changing one you did not create. The JSON layout uses PascalCase names
/// so existing saves load unchanged.
/// </summary>
public sealed class WorldSave
{
    /// <summary>Format version.</summary>
    public int Version = 1;

    /// <summary>World identity, such as "neo-los-angeles-v1".</summary>
    public string World = "";

    /// <summary>Where the player is.</summary>
    public WorldPoint Position;

    /// <summary>Map waypoint, or null.</summary>
    public WorldPoint Waypoint;

    /// <summary>Last safe point.</summary>
    public WorldPoint LastExtraction;

    /// <summary>"world" or "mission".</summary>
    public string Resume = "world";

    /// <summary>Last campaign mission cleared.</summary>
    public int Mission = 1;

    /// <summary>Active operative.</summary>
    public string Operative = "";

    /// <summary>Quest id to chosen branch id, or null.</summary>
    public Dict CompletedQuests = new();

    /// <summary>Quest id to objective index.</summary>
    public Dict ActiveQuests = new();

    /// <summary>Region id (int) to chosen branch id.</summary>
    public Dict DistrictChoices = new();

    /// <summary>Owned vehicle ids (a set: id to true).</summary>
    public Dict UnlockedVehicles = new();

    /// <summary>Active vehicle id, or "".</summary>
    public string ActiveVehicle = "";

    /// <summary>World clock, minutes.</summary>
    public double WorldTimeMinutes;

    /// <summary>Faction id to reputation.</summary>
    public Dict FactionReputation = new();

    /// <summary>Unlocked headquarters amenities (set).</summary>
    public Dict UnlockedHqAmenities = new();

    /// <summary>City the player is in, or "".</summary>
    public string CurrentCity = "";

    /// <summary>Operation id to times cleared.</summary>
    public Dict OperationClears = new();

    /// <summary>Venue ids the player has been inside (set).</summary>
    public Dict VisitedVenues = new();

    /// <summary>Venue ids whose hidden item has been found (set).</summary>
    public Dict VenueFinds = new();

    /// <summary>A first arrival in a city other than Los Angeles, which keeps its own record.</summary>
    public static WorldSave ArrivalIn(WorldDefinition city, int mission, string operative) => new()
    {
        World = city.Identity,
        Position = city.Skyport,
        LastExtraction = city.Skyport,
        Mission = LevelCatalog.ClampNumber(mission),
        Operative = OperativeRoster.Normalize(operative),
        UnlockedVehicles = new Dict { { "veh_starter_bike", true } },
    };

    /// <summary>A safe arrival after a mission; completion always resumes exploration.</summary>
    public static WorldSave AfterMission(int mission, string operative = OperativeRoster.Starter)
    {
        int number = LevelCatalog.ClampNumber(mission);
        WorldPoint safe = WorldCatalog.Definition.NearestStation(WorldCatalog.Entrances[number - 1].Position).Position;
        return new WorldSave
        {
            World = WorldCatalog.Identity,
            Position = safe,
            LastExtraction = safe,
            Mission = number,
            Operative = OperativeRoster.Normalize(operative),
            UnlockedVehicles = new Dict { { "veh_starter_bike", true } },
        };
    }

    /// <summary>An independent copy; points are shared because they are immutable.</summary>
    public WorldSave Copy()
    {
        var s = (WorldSave)MemberwiseClone();
        s.CompletedQuests = CompletedQuests.Duplicate();
        s.ActiveQuests = ActiveQuests.Duplicate();
        s.DistrictChoices = DistrictChoices.Duplicate();
        s.UnlockedVehicles = UnlockedVehicles.Duplicate();
        s.FactionReputation = FactionReputation.Duplicate();
        s.UnlockedHqAmenities = UnlockedHqAmenities.Duplicate();
        s.OperationClears = OperationClears.Duplicate();
        s.VisitedVenues = VisitedVenues.Duplicate();
        s.VenueFinds = VenueFinds.Duplicate();
        return s;
    }

    /// <summary>False for unsupported identities, unsafe coordinates or unknown modes.</summary>
    public bool Valid()
    {
        WorldDefinition city = CityRegistry.ForIdentity(World);
        if (Version != 1 || city == null || Position == null || LastExtraction == null)
            return false;
        return city.InBounds(Position) && city.InBounds(LastExtraction)
            && (Waypoint == null || city.InBounds(Waypoint))
            && Resume is "world" or "mission"
            && Mission >= 1 && Mission <= LevelCatalog.Count
            && OperativeRoster.RosterOrder.Contains(Operative)
            && (CurrentCity.Length == 0 || CityRegistry.ById(CurrentCity) != null);
    }

    /// <summary>A copy with a quest completed and any chosen branch recorded.</summary>
    public WorldSave WithQuestCompleted(string questId, string branchChoice)
    {
        WorldSave s = Copy();
        s.CompletedQuests[questId] = branchChoice == null ? default : Variant.From(branchChoice);
        s.ActiveQuests.Remove(questId);
        if (!string.IsNullOrEmpty(branchChoice))
        {
            QuestDefinition quest = CityRegistry.FindQuest(questId);
            if (quest != null)
                s.DistrictChoices[quest.RegionId] = branchChoice;
        }
        return s;
    }

    /// <summary>Value equality including the nested collections.</summary>
    public bool ValueEquals(WorldSave other) =>
        other != null && Version == other.Version && World == other.World && Position == other.Position
        && Waypoint == other.Waypoint && LastExtraction == other.LastExtraction && Resume == other.Resume
        && Mission == other.Mission && Operative == other.Operative
        && Math.Abs(WorldTimeMinutes - other.WorldTimeMinutes) <= 0.0001 && ActiveVehicle == other.ActiveVehicle
        && CurrentCity == other.CurrentCity
        && OperationClears.RecursiveEqual(other.OperationClears) && CompletedQuests.RecursiveEqual(other.CompletedQuests)
        && ActiveQuests.RecursiveEqual(other.ActiveQuests) && DistrictChoices.RecursiveEqual(other.DistrictChoices)
        && UnlockedVehicles.RecursiveEqual(other.UnlockedVehicles) && FactionReputation.RecursiveEqual(other.FactionReputation)
        && UnlockedHqAmenities.RecursiveEqual(other.UnlockedHqAmenities)
        && VisitedVenues.RecursiveEqual(other.VisitedVenues) && VenueFinds.RecursiveEqual(other.VenueFinds);

    /// <summary>The keys of a set as an array.</summary>
    private static Godot.Collections.Array Keys(Dict set) => new(set.Keys);

    /// <summary>A text value, or null for "".</summary>
    private static Variant OrNull(string text) => text.Length == 0 ? default : Variant.From(text);

    /// <summary>The save-file form: sets as arrays, integer keys as text.</summary>
    public Dict ToJsonDictionary()
    {
        var choices = new Dict();
        foreach (var (key, value) in DistrictChoices)
            choices[key.ToString()] = value;
        return new Dict
        {
            { "Version", Version }, { "World", World }, { "Position", Position.ToDictionary() },
            { "Waypoint", Waypoint == null ? default : Variant.From(Waypoint.ToDictionary()) },
            { "LastExtraction", LastExtraction.ToDictionary() }, { "Resume", Resume }, { "Mission", Mission },
            { "Operative", Operative }, { "CompletedQuests", CompletedQuests.Duplicate() },
            { "ActiveQuests", ActiveQuests.Duplicate() }, { "DistrictChoices", choices },
            { "UnlockedVehicles", Keys(UnlockedVehicles) }, { "ActiveVehicle", OrNull(ActiveVehicle) },
            { "WorldTimeMinutes", WorldTimeMinutes }, { "FactionReputation", FactionReputation.Duplicate() },
            { "UnlockedHqAmenities", Keys(UnlockedHqAmenities) }, { "CurrentCity", OrNull(CurrentCity) },
            { "OperationClears", OperationClears.Duplicate() },
            { "VisitedVenues", Keys(VisitedVenues) }, { "VenueFinds", Keys(VenueFinds) },
        };
    }

    /// <summary>Reads the save-file form; null when the data is not a world record.</summary>
    public static WorldSave FromJson(Variant data)
    {
        if (data.VariantType != Variant.Type.Dictionary)
            return null;
        Dict d = data.AsGodotDictionary();
        Variant Get(string key) => d.TryGetValue(key, out Variant value) ? value : default;
        string Text(string key) => Get(key).VariantType == Variant.Type.Nil ? "" : Get(key).ToString();
        Dict Map(string key) => Get(key).VariantType == Variant.Type.Dictionary ? Get(key).AsGodotDictionary() : new Dict();
        Dict Set(string key)
        {
            var result = new Dict();
            if (Get(key).VariantType == Variant.Type.Array)
            {
                foreach (Variant item in Get(key).AsGodotArray())
                    result[item.ToString()] = true;
            }
            return result;
        }
        Dict Numbers(string key)
        {
            var result = new Dict();
            foreach (var (name, value) in Map(key))
                result[name] = (long)value.AsDouble();
            return result;
        }

        var s = new WorldSave
        {
            Version = (int)Get("Version").AsDouble(),
            World = Text("World"),
            Position = WorldPoint.FromVariant(Get("Position")),
            Waypoint = WorldPoint.FromVariant(Get("Waypoint")),
            LastExtraction = WorldPoint.FromVariant(Get("LastExtraction")),
            Resume = Text("Resume"),
            Mission = (int)Get("Mission").AsDouble(),
            Operative = Text("Operative"),
            CompletedQuests = Map("CompletedQuests"),
            ActiveQuests = Numbers("ActiveQuests"),
            UnlockedVehicles = Set("UnlockedVehicles"),
            ActiveVehicle = Text("ActiveVehicle"),
            WorldTimeMinutes = Get("WorldTimeMinutes").AsDouble(),
            FactionReputation = Numbers("FactionReputation"),
            UnlockedHqAmenities = Set("UnlockedHqAmenities"),
            CurrentCity = Text("CurrentCity"),
            OperationClears = Numbers("OperationClears"),
            VisitedVenues = Set("VisitedVenues"),
            VenueFinds = Set("VenueFinds"),
        };
        foreach (var (key, value) in Map("DistrictChoices"))
            s.DistrictChoices[key.ToString().ToInt()] = value;
        return s;
    }
}
