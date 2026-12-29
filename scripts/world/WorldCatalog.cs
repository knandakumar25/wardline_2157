using System;
using System.Collections.Generic;
using System.Linq;

namespace Wardline;

/// <summary>The Los Angeles world: version-one authored geography. Ids and seed math stay stable.</summary>
public static class WorldCatalog
{
    /// <summary>Surface size in metres.</summary>
    public const int Size = 128000;

    /// <summary>District width in metres.</summary>
    public const int RegionSize = 32000;

    /// <summary>Chunk width in metres.</summary>
    public const int ChunkSize = 128;

    /// <summary>Save identity.</summary>
    public const string Identity = "neo-los-angeles-v1";

    /// <summary>Earlier name of this same world, still present in existing saves.</summary>
    public const string LegacyIdentity = "neo-kyoto-v1";

    /// <summary>The exploration scene.</summary>
    public const string Scene = "res://scenes/world/neo_kyoto.tscn";

    private static Region[] _regions;
    private static Station[] _stations;
    private static Entrance[] _entrances;
    private static Landmark[] _landmarks;
    private static WorldDefinition _definition;

    /// <summary>The sixteen districts in north-up row-major order.</summary>
    public static IReadOnlyList<Region> Regions => _regions ??= new (string Name, string Biome)[]
    {
        ("Angeles Crest Highlands", "highland"), ("Castaic Aqueduct Reservoir", "reservoir"), ("San Gabriel Peaks", "mountain"),
        ("Malibu Coast", "coast"), ("Topanga Canyon Preserve", "forest"), ("Historic Core & Little Tokyo", "palace"),
        ("Downtown LA Core", "tower"), ("San Pedro Harbor", "harbor"), ("Mojave Solar Belt", "solar"),
        ("Concrete Wards & LA River", "concrete"), ("Century Citadel Ring", "citadel"), ("Santa Monica Coast", "coast"),
        ("Kurogane Ridge Escarpment", "mountain"), ("Alameda Rustrail Belt", "rail"), ("Vernon Foundry Basin", "foundry"),
        ("Ballona Reclamation Wetlands", "wetland"),
    }.Select((r, i) => new Region(i, r.Name, r.Biome)).ToArray();

    /// <summary>256 transit endpoints on the arterial grid.</summary>
    public static IReadOnlyList<Station> Stations => _stations ??= Enumerable.Range(0, 256)
        .Select(i => new Station(i, new WorldPoint(4000 + (i % 16) * 8000, 4000 + (i / 16) * 8000))).ToArray();

    /// <summary>Mission terminals on cleared road shoulders within 24 m of transit.</summary>
    public static IReadOnlyList<Entrance> Entrances => _entrances ??= new[] { 85, 149, 213, 154, 88, 88, 234, 155, 155, 155, 155, 155 }
        .Select((station, i) =>
        {
            WorldPoint p = Stations[station].Position;
            int layer = i == 5 ? 1 : i == 6 ? 2 : 0;
            return new Entrance(i + 1, new WorldPoint(p.X + 20 + (i >= 7 ? (i - 7) * 6 : 0), p.Y, layer));
        }).ToArray();

    /// <summary>Forty-eight destinations on station plazas and local routes.</summary>
    public static IReadOnlyList<Landmark> Landmarks
    {
        get
        {
            if (_landmarks != null)
                return _landmarks;
            string[] names =
            {
                "Cedar Gate", "Skywatch Monastery", "Eagle Overlook", "Cloudstep Landing", "Floodgate Cathedral", "Mirrorwater Promenade",
                "Stormbreak Camp", "Thunder Observatory", "Lightning Saddle", "Northlight Quay", "Beacon of Dawn", "Aurora Strand",
                "Cedarwild Lodge", "Rootglass Conservatory", "Firefly Glade", "Lantern Plaza", "Kurogane Palace Walls", "Moonbridge Garden",
                "Meridian Square", "Registry Needle", "Skyline Terrace", "Eastlight Exchange", "Tidal Customs House", "Crane Sunset Pier",
                "Sunwheel Plaza", "Helios Array", "Golden Orchard", "Concrete Junction", "The Suspended Forum", "Rainline Viaduct",
                "Citadel Forecourt", "Spire of Axiom", "Silent Ramparts", "Tideglass Landing", "Sea Prism Lighthouse", "Blueglass Strand",
                "Kurogane Trailhead", "Blackstone Shrine", "Windcut Ridge", "Rustrail Concourse", "Iron Memory Depot", "Ember Railcut",
                "Foundry Exchange", "Vulcan Furnace", "Cinderwater Basin", "Reclamation Landing", "Reedglass Observatory", "Heron Sanctuary",
            };
            string[] kinds = { "plaza", "architecture", "scenic" };
            return _landmarks = names.Select((name, i) =>
            {
                int r = i / 3;
                WorldPoint p = Stations[(r / 4 * 4 + 1) * 16 + r % 4 * 4 + 1].Position;
                return new Landmark(i, name, kinds[i % 3], p.WithX(p.X + i % 3 * 128));
            }).ToArray();
        }
    }

    /// <summary>Downtown and Foundry elevators.</summary>
    public static IReadOnlyList<WorldPoint> Elevators => new[] { Stations[88].Position, Stations[234].Position };

    /// <summary>The river spine.</summary>
    public static IReadOnlyList<WorldPoint> River => new WorldPoint[]
    {
        new(48000, 0), new(52000, 24000), new(60000, 40000), new(62000, 64000), new(72000, 80000), new(90000, 104000),
        new(116000, 128000),
    };

    /// <summary>This world as data. The Skyport stands south of the Little Tokyo station.</summary>
    public static WorldDefinition Definition => _definition ??= new WorldDefinition(BuildContent,
        _ => VenueCatalog.In("los-angeles").SelectMany(venue => venue.Ground).ToArray())
    {
        Id = "los-angeles",
        Identity = Identity,
        DisplayName = "Neo-Los Angeles",
        MapTitle = "Neo-Los Angeles 2157 · 128 × 128 km",
        Size = Size,
        RegionColumns = 4,
        RegionSize = RegionSize,
        Regions = Regions,
        Stations = Stations,
        Entrances = Entrances,
        Landmarks = Landmarks,
        Elevators = Elevators,
        LayerNames = new[] { "Surface", "Downtown underground", "Foundry underworks" },
        River = River,
        CoastStartX = 124000.0,
        Lakes = new[] { new LakeFootprint(1, 48000, 16000, 7000, 9000) },
        RailY = 108000.0,
        UrbanRegionIds = new HashSet<int> { 5, 6, 7, 9, 10, 13, 14 },
        PropKind = PropKindFor,
        ArtFolder = "res://assets/world/",
        Skyport = new WorldPoint(44000, 44060),
    };

    /// <summary>Art module for a generated prop, from its district and urban flag.</summary>
    private static int PropKindFor(int region, bool urban, long hash)
    {
        if (urban)
            return region switch { 5 => 1, 13 or 14 => 3, 10 => 4, _ => 0 };
        return region switch { 0 or 2 or 12 => 6, 8 => 7, _ => 5 };
    }

    /// <summary>Only the slice quests, listed safehouses and the four built operations are in play.</summary>
    private static CityContent BuildContent() => new(WorldQuestRules.PlayableQuests, WorldContentCatalog.Residents,
        WorldContentCatalog.Interiors, new HashSet<string> { "safehouse_old_kyoto", "safehouse_concrete_wards" },
        WorldContentCatalog.SideOperations.Where(o => WorldContentCatalog.BuiltSideOperationIds.Contains(o.Id)).ToList());
}
