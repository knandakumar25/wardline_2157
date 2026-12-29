using Godot;

namespace Wardline;

/// <summary>
/// The outside of each venue, built full size around its door. The door is at the origin and the
/// building stands north of it (towards -Z).
/// </summary>
public static partial class VenueFacade
{
    /// <summary>How far the station's tracks run each way from its door, metres.</summary>
    public const float TrackReach = 50f;

    /// <summary>Where the station's tracks pass, metres north of the door.</summary>
    public static readonly float[] TrackZ = { -15f, -19f };

    private const float StationHalfWidth = 20f, MuseumHalfWidth = 17f;

    /// <summary>The ground the building stands on and blocks, metres: width, and depth north of the door.</summary>
    public static Vector2 Footprint(VenueKind kind) => kind switch
    {
        VenueKind.TrainStation => new Vector2(StationHalfWidth * 2, 22),
        VenueKind.Museum => new Vector2(MuseumHalfWidth * 2, 16),
        VenueKind.Mall => new Vector2(48, 16),
        VenueKind.Airport => new Vector2(58, 12),
        VenueKind.School => new Vector2(34, 14),
        VenueKind.Store => new Vector2(22, 11),
        VenueKind.Theater => new Vector2(28, 16),
        VenueKind.Seaport => new Vector2(60, 44),
        _ => new Vector2(56, 40),
    };

    /// <summary>How far each way, and how far north of the door, scenery is kept away.</summary>
    public static (float Half, float Depth) Cleared(VenueKind kind) => kind switch
    {
        VenueKind.TrainStation => (TrackReach + 4, 26),
        VenueKind.Airport => (42, 46),
        _ => (Footprint(kind).X / 2 + 6, Footprint(kind).Y + 6),
    };

    /// <summary>Builds the venue's exterior under a node placed at its door.</summary>
    public static void Build(Node3D parent, Venue venue)
    {
        Color accent = venue.Accent;
        switch (venue.Kind)
        {
            case VenueKind.TrainStation: Station(parent, accent); break;
            case VenueKind.Museum: Museum(parent, accent); break;
            case VenueKind.Mall: Mall(parent, accent); break;
            case VenueKind.Airport: Airport(parent, accent); break;
            case VenueKind.School: School(parent, accent); break;
            case VenueKind.Store: Store(parent, accent); break;
            case VenueKind.Theater: Theater(parent, accent); break;
            case VenueKind.Seaport: Seaport(parent, accent); break;
            case VenueKind.Zoo: Zoo(parent, accent); break;
            default: ThemePark(parent, accent); break;
        }
    }

    /// <summary>A ticket hall with a clock in front of an open train shed, with the tracks running through.</summary>
    private static void Station(Node3D parent, Color accent)
    {
        var stone = Matte(new Color("8b93a7"));
        var dark = Matte(new Color("39405a"));
        var glass = NeonCity.Glow(accent.Darkened(0.35f));

        // The ticket hall: 28 m of brick, a row of lit windows, a raised middle with the clock.
        Box(parent, new Vector3(28, 8, 8), new Vector3(0, 4, -5), stone);
        Box(parent, new Vector3(29, 0.6f, 8.8f), new Vector3(0, 8.3f, -5), dark);
        Box(parent, new Vector3(9, 4, 8.4f), new Vector3(0, 10, -5), stone);
        Box(parent, new Vector3(10, 0.6f, 9.2f), new Vector3(0, 12.3f, -5), dark);
        for (float x = -12; x <= 12; x += 3)
        {
            if (Mathf.Abs(x) < 3)
                continue;
            Box(parent, new Vector3(1.6f, 2.4f, 0.1f), new Vector3(x, 3, -0.95f), glass);
            Box(parent, new Vector3(1.6f, 1.4f, 0.1f), new Vector3(x, 6.2f, -0.95f), glass);
        }
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 1.6f, BottomRadius = 1.6f, Height = 0.2f },
            MaterialOverride = NeonCity.Glow(new Color("fff2c8")),
            Position = new Vector3(0, 9.8f, -0.7f),
            RotationDegrees = new Vector3(90, 0, 0),
        });
        Box(parent, new Vector3(0.14f, 1.1f, 0.1f), new Vector3(0, 10.3f, -0.5f), dark);
        Box(parent, new Vector3(0.8f, 0.14f, 0.1f), new Vector3(0.35f, 9.8f, -0.5f), dark);
        Box(parent, new Vector3(8, 0.3f, 2.4f), new Vector3(0, 3.8f, -0.2f), dark);

        // The shed: wider than the hall, open above so the train shows, with a portal at each end.
        Box(parent, new Vector3(StationHalfWidth * 2, 0.3f, 12), new Vector3(0, 0.1f, -16), dark);
        Box(parent, new Vector3(StationHalfWidth * 2, 7, 0.8f), new Vector3(0, 3.5f, -22), stone);
        foreach (float side in new[] { -1f, 1f })
        {
            float x = side * StationHalfWidth;
            // End wall around the opening the tracks pass through.
            Box(parent, new Vector3(1.4f, 8, 3), new Vector3(x, 4, -10.5f), stone);
            Box(parent, new Vector3(1.4f, 8, 1), new Vector3(x, 4, -21.8f), stone);
            Box(parent, new Vector3(1.6f, 1.6f, 13), new Vector3(x, 8.2f, -15.8f), stone);
            foreach (float z in new[] { -12f, -21.2f })
                Box(parent, new Vector3(1.7f, 6.6f, 0.25f), new Vector3(x, 3.3f, z), NeonCity.Glow(accent));
            Box(parent, new Vector3(1.7f, 0.25f, 9.2f), new Vector3(x, 7.3f, -16.6f), NeonCity.Glow(accent));
        }
        for (float x = -15; x <= 15; x += 10)
            Box(parent, new Vector3(0.5f, 0.5f, 13), new Vector3(x, 8.6f, -15.8f), dark);

        // Tracks through the shed and on out both sides, with a train standing on the near one.
        for (float x = -TrackReach; x <= TrackReach; x += 4)
        {
            foreach (float z in TrackZ)
                Kit(parent, "train/track-single", new Vector3(x, 0.3f, z), 4f, 90);
        }
        string[] cars = { "a", "b", "c", "b", "c" };
        for (int i = 0; i < cars.Length; i++)
            Kit(parent, "train/train-electric-city-" + cars[i], new Vector3(8 + i * 6.8f, 0.5f, TrackZ[0]), 2.8f, 90);
    }

    /// <summary>A wide stone front with steps, six columns, banners and a pediment.</summary>
    private static void Museum(Node3D parent, Color accent)
    {
        var stone = Matte(new Color("b9ab98"));
        var pale = Matte(new Color("ddd2c0"));
        var dark = Matte(new Color("4a3f5c"));
        var glass = NeonCity.Glow(accent.Darkened(0.35f));

        Box(parent, new Vector3(MuseumHalfWidth * 2, 10, 12), new Vector3(0, 5, -10), stone);
        Box(parent, new Vector3(MuseumHalfWidth * 2 + 1, 0.8f, 13), new Vector3(0, 10.4f, -10), dark);
        Box(parent, new Vector3(14, 3, 9), new Vector3(0, 12.2f, -10), stone);
        Box(parent, new Vector3(15, 0.5f, 10), new Vector3(0, 13.9f, -10), dark);
        // Portico: steps, columns, beam and pediment.
        Box(parent, new Vector3(24, 0.3f, 4.4f), new Vector3(0, 0.15f, -2.8f), pale);
        foreach (float x in new[] { -10.5f, -6.5f, -2.8f, 2.8f, 6.5f, 10.5f })
        {
            parent.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.7f, Height = 7.4f },
                MaterialOverride = pale,
                Position = new Vector3(x, 4, -2),
            });
        }
        Box(parent, new Vector3(23, 1.2f, 4), new Vector3(0, 8.3f, -2.6f), pale);
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new PrismMesh { Size = new Vector3(23, 3.6f, 3.6f) },
            MaterialOverride = stone,
            Position = new Vector3(0, 10.7f, -2.6f),
        });
        foreach (float side in new[] { -1f, 1f })
        {
            Box(parent, new Vector3(2.2f, 6, 0.15f), new Vector3(side * 14, 5.4f, -3.9f), NeonCity.Glow(accent.Darkened(0.15f)));
            foreach (float x in new[] { 4.6f, 8.5f })
                Box(parent, new Vector3(1.8f, 3.4f, 0.1f), new Vector3(side * x, 3.4f, -3.95f), glass);
        }
    }

    /// <summary>A kit model standing at a point: scale for track pieces, otherwise its longest side in metres.</summary>
    private static void Kit(Node3D parent, string model, Vector3 position, float size, float degrees) =>
        VenueModels.Add(parent, model, position, size, degrees, !model.StartsWith("train/"), out _);

    /// <summary>A plain box.</summary>
    private static void Box(Node3D parent, Vector3 size, Vector3 position, Material material) =>
        parent.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = material, Position = position });

    /// <summary>A plain material in one colour.</summary>
    private static StandardMaterial3D Matte(Color colour) => new() { AlbedoColor = colour };
}
