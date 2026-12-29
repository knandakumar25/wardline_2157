using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>The kinds of building that can be walked into.</summary>
public enum VenueKind { Museum, TrainStation, Mall, Airport, School, Store, Theater, Seaport, Zoo, ThemePark }

/// <summary>What a place inside a venue does when used.</summary>
public enum SpotKind { Exit, Person, Exhibit, Find }

/// <summary>
/// A person, exhibit, hidden item or the way out. At is metres from the room's centre, +Y towards the
/// door. Model is a path under the Kenney folder, or "" for none. Name and Line are English sources.
/// </summary>
public sealed record VenueSpot(SpotKind Kind, string Name, string Line, Vector2 At, string Model = "", float Degrees = 0, Vector2 Offset = default);

/// <summary>
/// A piece of scenery, scaled from its model and turned by Degrees. Solid pieces block walking. Lift
/// raises it off the floor, to stand it on furniture. With Fit, Scale is the longest side in metres.
/// </summary>
public sealed record VenueProp(string Model, Vector2 At, float Scale, float Degrees = 0, bool Solid = true, float Lift = 0, bool Fit = false);

/// <summary>A building in a city: its door in the world and what is inside.</summary>
public sealed record Venue(string Id, string CityId, VenueKind Kind, string Name, WorldPoint Door, Vector2 Room,
    Color Floor, Color Wall, Color Accent, IReadOnlyList<VenueProp> Props, IReadOnlyList<VenueSpot> Spots)
{
    /// <summary>Where railway lines cross the room from wall to wall, metres from its centre.</summary>
    public IReadOnlyList<float> Tracks { get; init; } = System.Array.Empty<float>();

    /// <summary>Where the player appears, just inside the door.</summary>
    public Vector2 Entry => new(0, Room.Y / 2 - 1.5f);

    /// <summary>Water, which is drawn and cannot be walked on.</summary>
    public IReadOnlyList<Rect2> Water { get; init; } = System.Array.Empty<Rect2>();

    /// <summary>Fenced animal paddocks.</summary>
    public IReadOnlyList<Rect2> Pens { get; init; } = System.Array.Empty<Rect2>();

    /// <summary>A raised stage, or an empty rectangle.</summary>
    public Rect2 Stage { get; init; }

    /// <summary>Where a fountain stands, if there is one.</summary>
    public Vector2? Fountain { get; init; }

    /// <summary>Where a Ferris wheel stands, if there is one.</summary>
    public Vector2? Wheel { get; init; }

    /// <summary>Grounds under the sky, with a low fence in place of walls.</summary>
    public bool OpenAir => Kind is VenueKind.Seaport or VenueKind.Zoo or VenueKind.ThemePark;

    /// <summary>Points whose surroundings are kept free of scenery, for the building and its grounds.</summary>
    public IEnumerable<WorldPoint> Ground
    {
        get
        {
            (float half, float depth) = VenueFacade.Cleared(Kind);
            for (float x = -half; x <= half; x += 20)
            {
                for (float y = 0; y <= depth; y += 20)
                    yield return new WorldPoint(Door.X + x, Door.Y - y, Door.Layer);
            }
        }
    }
}

/// <summary>
/// The buildings of every city. Each kind has one layout; a city supplies its names and words. So far
/// only Los Angeles has them.
/// </summary>
public static partial class VenueCatalog
{
    private const string Furniture = "furniture/", Train = "train/";

    private static Venue[] _all;

    /// <summary>Every venue.</summary>
    public static IReadOnlyList<Venue> All => _all ??= new[]
    {
        Museum("los-angeles", "la_museum", "Little Tokyo Museum of Memory", new WorldPoint(43870, 44040), new Color("e8bd76"),
            ("Curator Aiko", "We kept what the occupation tried to throw away. Take your time."),
            ("Student Ren", "My grandmother's street is in that model. She says the lanterns were brighter."),
            ("Street Model", "Little Tokyo as it stood before the occupation, built from memory by its residents."),
            ("Survey Drone", "An occupation drone, opened up and switched off. It once watched this block."),
            ("Founders' Shelf", "Letters, ledgers and photographs from the families who opened the first shops."),
            ("Paper Crane", "A folded crane left behind the shelves. Inside it says: we are still here.")),
        Station("los-angeles", "la_station", "Little Tokyo Station", new WorldPoint(43870, 43985), new Color("4edee5"),
            ("Conductor Mateo", "The line to the harbor runs again. Slowly, but it runs."),
            ("Traveler Priya", "I have waited a year for a train that goes somewhere I chose."),
            ("Departure Board", "Harbor Line on time. Foundry Line suspended. No Valley Line service since the occupation."),
            ("Ticket Window", "The shutter is down. A sign says fares are free until the city is rebuilt."),
            ("Waiting Train", "A city electric, patched with mismatched panels and ready to leave."),
            ("Old Ticket", "A paper ticket from before the war, wedged behind the bench. Destination: home.")),
    }.Concat(OtherLosAngeles()).ToArray();

    /// <summary>The venues of one city.</summary>
    public static IEnumerable<Venue> In(string cityId) => All.Where(venue => venue.CityId == cityId);

    /// <summary>The museum layout: a large hall in three galleries, with the hidden item behind the shelves.</summary>
    private static Venue Museum(string city, string id, string name, WorldPoint door, Color accent,
        (string, string) curator, (string, string) visitor, (string, string) model, (string, string) drone,
        (string, string) shelf, (string, string) find)
    {
        var props = new List<VenueProp>
        {
            new(Furniture + "desk", new Vector2(-14, 9), 3.5f),
            new(Furniture + "chairDesk", new Vector2(-14, 7.6f), 3.5f, 180),
            new(Furniture + "computerScreen", new Vector2(-14.6f, 9), 3.5f, 0, false, 1.3f),
            new(Furniture + "tableCoffee", new Vector2(-12, -4), 5f),
        };
        // The street model: little buildings laid out on the table.
        string[] blocks = { "a", "c", "e", "h", "b", "d" };
        for (int i = 0; i < blocks.Length; i++)
            props.Add(new("city_commercial/building-" + blocks[i], new Vector2(-13.1f + i * 0.45f, -4 + (i % 2 == 0 ? -0.3f : 0.3f)),
                0.35f, 0, false, 1.05f));
        // Two rows of benches down the middle, and shelves along the back.
        foreach (float x in new[] { -6f, 6f })
        {
            props.Add(new(Furniture + "bench", new Vector2(x, 2), 3.5f));
            props.Add(new(Furniture + "bench", new Vector2(x, 8), 3.5f));
        }
        foreach (float x in new[] { 8.5f, 12f, 15.5f })
            props.Add(new(Furniture + "bookcaseClosedWide", new Vector2(x, -11), 4f));
        foreach (float x in new[] { -15.5f, -12f })
            props.Add(new(Furniture + "bookcaseOpen", new Vector2(x, -12.6f), 4f));
        foreach (float x in new[] { -18f, -7f, 7f, 18f })
            props.Add(new(Furniture + "lampRoundFloor", new Vector2(x, -12), 3.5f));
        foreach (float x in new[] { -18f, -10f, 10f, 18f })
            props.Add(new(Furniture + "pottedPlant", new Vector2(x, 12), 4.5f));
        // Visitors who are only looking around.
        props.Add(new("mini_characters/character-female-a", new Vector2(5, -3), 2.7f, 180));
        props.Add(new("mini_characters/character-male-b", new Vector2(14, 3), 2.7f, 120));
        props.Add(new("mini_characters/character-female-f", new Vector2(-15, 1), 2.7f, -100));
        var spots = new[]
        {
            new VenueSpot(SpotKind.Person, curator.Item1, curator.Item2, new Vector2(-12, 9), "mini_characters/character-female-b"),
            new VenueSpot(SpotKind.Person, visitor.Item1, visitor.Item2, new Vector2(-8.5f, -2), "mini_characters/character-male-c"),
            new VenueSpot(SpotKind.Exhibit, model.Item1, model.Item2, new Vector2(-12, -4)),
            new VenueSpot(SpotKind.Exhibit, drone.Item1, drone.Item2, new Vector2(0, -7), "built/drone"),
            new VenueSpot(SpotKind.Exhibit, shelf.Item1, shelf.Item2, new Vector2(11, -9.2f)),
            new VenueSpot(SpotKind.Find, find.Item1, find.Item2, new Vector2(13.8f, -12.8f)),
        };
        return new Venue(id, city, VenueKind.Museum, name, door, new Vector2(40, 28), new Color("2c2438"),
            new Color("4a3f5c"), accent, props, spots);
    }

    /// <summary>
    /// The station layout: a long concourse in front of two tracks that run in through one wall and out
    /// through the other, with a train standing at the platform.
    /// </summary>
    private static Venue Station(string city, string id, string name, WorldPoint door, Color accent,
        (string, string) conductor, (string, string) traveler, (string, string) board, (string, string) window,
        (string, string) train, (string, string) find)
    {
        float[] tracks = { -12f, -6f };
        var props = new List<VenueProp>();
        // Track pieces run past both walls, into the dark beyond the openings.
        for (int i = -12; i <= 12; i++)
        {
            foreach (float z in tracks)
                props.Add(new(Train + "track-single", new Vector2(i * 4, z), 4f, 90, false));
        }
        string[] cars = { "a", "b", "c", "b", "c" };
        for (int i = 0; i < cars.Length; i++)
            props.Add(new(Train + "train-electric-city-" + cars[i], new Vector2(-13.6f + i * 6.8f, -6), 2.8f, 90, false));
        foreach (float x in new[] { -18f, -11f, 11f, 18f })
        {
            props.Add(new(Furniture + "bench", new Vector2(x, 2), 3.5f));
            props.Add(new(Furniture + "bench", new Vector2(x, 8), 3.5f));
        }
        foreach (float x in new[] { -5f, 5f })
            props.Add(new(Furniture + "bench", new Vector2(x, 6), 3.5f));
        foreach (float x in new[] { -25f, -8f, 8f, 25f })
        {
            props.Add(new(Furniture + "lampSquareFloor", new Vector2(x, -2.5f), 3.5f));
            props.Add(new(Furniture + "pottedPlant", new Vector2(x, 13), 4.5f));
            props.Add(new(Furniture + "trashcan", new Vector2(x + 1.8f, 13), 3.5f));
        }
        // The ticket booth stands against the west wall.
        props.Add(new("built/ticketbooth", new Vector2(-25.8f, 5), 0, 90));
        props.Add(new(Furniture + "cardboardBoxClosed", new Vector2(21, -2.5f), 4.5f));
        props.Add(new(Furniture + "cardboardBoxClosed", new Vector2(22.4f, -2), 3.5f, 30));
        // Travellers waiting about.
        props.Add(new("mini_characters/character-male-b", new Vector2(12, -2.8f), 2.7f, 180));
        props.Add(new("mini_characters/character-female-e", new Vector2(-14, 5), 2.7f, 60));
        props.Add(new("mini_characters/character-male-g", new Vector2(8, 10), 2.7f, -40));
        var spots = new[]
        {
            new VenueSpot(SpotKind.Person, conductor.Item1, conductor.Item2, new Vector2(-8, -2.6f), "mini_characters/character-male-d"),
            new VenueSpot(SpotKind.Person, traveler.Item1, traveler.Item2, new Vector2(5, 4), "mini_characters/character-female-d"),
            new VenueSpot(SpotKind.Exhibit, board.Item1, board.Item2, new Vector2(17, -1), "board"),
            new VenueSpot(SpotKind.Exhibit, window.Item1, window.Item2, new Vector2(-23, 5)),
            new VenueSpot(SpotKind.Exhibit, train.Item1, train.Item2, new Vector2(2, -3.2f)),
            new VenueSpot(SpotKind.Find, find.Item1, find.Item2, new Vector2(-18, 0.6f)),
        };
        return new Venue(id, city, VenueKind.TrainStation, name, door, new Vector2(56, 30), new Color("1f2b3a"),
            new Color("33475c"), accent, props, spots) { Tracks = tracks };
    }
}
