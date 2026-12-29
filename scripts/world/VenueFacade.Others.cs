using Godot;

namespace Wardline;

/// <summary>The outsides of the mall, airport, school, store, theater, seaport, zoo and theme park.</summary>
public static partial class VenueFacade
{
    private static readonly Color Stone = new("9a93a8"), Brick = new("a2604c"), Dark = new("39405a"), Pale = new("d8d2c4"),
        Water = new("24657c"), Sand = new("b9a27e"), Wood = new("7a5a3a");

    /// <summary>A hall with a roof and rows of lit windows, its front just behind the door.</summary>
    private static void Block(Node3D parent, float width, float height, float depth, Color walls, Color lit)
    {
        float middle = -1 - depth / 2;
        Box(parent, new Vector3(width, height, depth), new Vector3(0, height / 2, middle), Matte(walls));
        Box(parent, new Vector3(width + 0.8f, 0.6f, depth + 0.8f), new Vector3(0, height + 0.3f, middle), Matte(Dark));
        for (float y = 3; y < height - 1; y += 3.2f)
        {
            for (float x = -width / 2 + 2.5f; x <= width / 2 - 2.5f; x += 3.5f)
            {
                if (Mathf.Abs(x) > 3 || y > 4)
                    Box(parent, new Vector3(2, 1.8f, 0.1f), new Vector3(x, y, -0.95f), NeonCity.Glow(lit));
            }
        }
    }

    /// <summary>A wide glass-fronted mall with a raised atrium and awnings.</summary>
    private static void Mall(Node3D parent, Color accent)
    {
        Block(parent, 48, 9, 16, Stone, accent.Darkened(0.35f));
        Box(parent, new Vector3(14, 6, 10), new Vector3(0, 11.5f, -9), NeonCity.Glow(accent.Darkened(0.55f)));
        Box(parent, new Vector3(15, 0.5f, 11), new Vector3(0, 14.7f, -9), Matte(Dark));
        for (float x = -20; x <= 20; x += 8)
        {
            if (x != 0)
                Box(parent, new Vector3(5.5f, 0.3f, 2), new Vector3(x, 2.6f, -0.2f), Matte(accent.Darkened(0.1f)));
        }
        Box(parent, new Vector3(20, 1.4f, 0.2f), new Vector3(0, 8.2f, -0.9f), NeonCity.Glow(accent));
    }

    /// <summary>A glass terminal, a control tower, and craft standing beside a runway.</summary>
    private static void Airport(Node3D parent, Color accent)
    {
        Block(parent, 36, 8, 12, Pale, accent.Darkened(0.3f));
        Box(parent, new Vector3(4, 20, 4), new Vector3(-24, 10, -9), Matte(Stone));
        Box(parent, new Vector3(7, 3, 7), new Vector3(-24, 21.5f, -9), NeonCity.Glow(accent.Darkened(0.2f)));
        Box(parent, new Vector3(8, 0.5f, 8), new Vector3(-24, 23.2f, -9), Matte(Dark));
        Box(parent, new Vector3(78, 0.15f, 16), new Vector3(0, 0.08f, -34), Matte(new Color("2a2f3d")));
        for (float x = -36; x <= 36; x += 6)
            Box(parent, new Vector3(3, 0.05f, 0.4f), new Vector3(x, 0.18f, -34), NeonCity.Glow(new Color("fff2c8")));
        VenuePieces.Build(parent, "built/cargoplane", new Vector3(-12, 0.15f, -23), 0, 14);
        VenuePieces.Build(parent, "built/airliner", new Vector3(8, 0.15f, -34), 0, 14);
        // The hangar: an arched roof over dark doors.
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 7, BottomRadius = 7, Height = 12 }, MaterialOverride = Matte(Stone),
            Position = new Vector3(28, 0, -20), RotationDegrees = new Vector3(90, 0, 0),
        });
        Box(parent, new Vector3(10, 4.5f, 0.2f), new Vector3(28, 2.25f, -13.9f), Matte(Dark));
    }

    /// <summary>A brick school with a clock gable and a flag.</summary>
    private static void School(Node3D parent, Color accent)
    {
        Block(parent, 34, 8, 14, Brick, accent.Darkened(0.2f));
        Box(parent, new Vector3(9, 4, 14.4f), new Vector3(0, 10, -8), Matte(Brick));
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new PrismMesh { Size = new Vector3(10, 3, 15) }, MaterialOverride = Matte(Dark), Position = new Vector3(0, 13.5f, -8),
        });
        Box(parent, new Vector3(2.2f, 2.2f, 0.1f), new Vector3(0, 10.4f, -0.75f), NeonCity.Glow(new Color("fff2c8")));
        Box(parent, new Vector3(0.2f, 11, 0.2f), new Vector3(15, 5.5f, 1), Matte(Pale));
        Box(parent, new Vector3(3, 1.8f, 0.1f), new Vector3(16.6f, 10, 1), Matte(accent));
    }

    /// <summary>A small market with a striped awning and crates outside.</summary>
    private static void Store(Node3D parent, Color accent)
    {
        Block(parent, 22, 6, 11, Pale, accent.Darkened(0.3f));
        for (int i = 0; i < 12; i++)
            Box(parent, new Vector3(1.6f, 0.25f, 2.4f), new Vector3(-8.8f + i * 1.6f, 3.6f, 0), Matte(i % 2 == 0 ? accent : Pale));
        Box(parent, new Vector3(12, 1.6f, 0.2f), new Vector3(0, 5, -0.9f), NeonCity.Glow(accent));
        Kit(parent, "mini_shop/display-fruit", new Vector3(-6, 0, 0.4f), 3, 0);
        Kit(parent, "mini_shop/display-bread", new Vector3(6, 0, 0.4f), 3, 0);
    }

    /// <summary>A theater with a lit marquee and a tall sign.</summary>
    private static void Theater(Node3D parent, Color accent)
    {
        Block(parent, 28, 11, 16, new Color("5a3348"), accent.Darkened(0.55f));
        Box(parent, new Vector3(14, 1.4f, 3.4f), new Vector3(0, 4.4f, 0.4f), NeonCity.Glow(new Color("fff2c8")));
        Box(parent, new Vector3(14.4f, 0.4f, 3.8f), new Vector3(0, 5.3f, 0.4f), Matte(accent));
        for (float x = -6.5f; x <= 6.5f; x += 1.3f)
            Box(parent, new Vector3(0.35f, 0.35f, 0.2f), new Vector3(x, 3.6f, 2.1f), NeonCity.Glow(new Color("ffd166")));
        Box(parent, new Vector3(3, 12, 1), new Vector3(-11, 10, -0.4f), NeonCity.Glow(accent));
    }

    /// <summary>A quay with water behind it, ships alongside and cranes.</summary>
    private static void Seaport(Node3D parent, Color accent)
    {
        Box(parent, new Vector3(60, 0.15f, 16), new Vector3(0, 0.05f, -9), Matte(new Color("5c5f66")));
        Box(parent, new Vector3(60, 0.1f, 28), new Vector3(0, 0.06f, -31), NeonCity.Glow(Water));
        Kit(parent, "watercraft/ship-cargo-a", new Vector3(-12, 0.2f, -25), 30, 90);
        Kit(parent, "watercraft/ship-ocean-liner-small", new Vector3(16, 0.2f, -37), 22, -90);
        Kit(parent, "watercraft/boat-fishing-small", new Vector3(12, 0.2f, -21), 7, 90);
        Kit(parent, "watercraft/cargo-container-a", new Vector3(-22, 0, -8), 8, 0);
        Kit(parent, "watercraft/cargo-container-b", new Vector3(-22, 0, -12), 8, 0);
        Kit(parent, "watercraft/cargo-pile-a", new Vector3(21, 0, -9), 7, 0);
        foreach (float x in new[] { -6f, 8f })
        {
            Box(parent, new Vector3(1, 14, 1), new Vector3(x, 7, -15), Matte(accent.Darkened(0.2f)));
            Box(parent, new Vector3(0.8f, 0.8f, 12), new Vector3(x, 14, -19), Matte(accent));
            Box(parent, new Vector3(0.15f, 6, 0.15f), new Vector3(x, 11, -24), Matte(Dark));
        }
        Fence(parent, 60, 16, Wood);
    }

    /// <summary>A fenced refuge with an arched gate and animals to be seen from the street.</summary>
    private static void Zoo(Node3D parent, Color accent)
    {
        Fence(parent, 56, 40, Wood);
        Arch(parent, accent);
        Kit(parent, "../poly_by_google/elephant", new Vector3(-18, 0, -18), 8, 20);
        Kit(parent, "../poly_by_google/giraffe", new Vector3(2, 0, -28), 6, 0);
        Kit(parent, "../poly_by_google/panda", new Vector3(18, 0, -16), 5, -20);
        Kit(parent, "../poly_by_google/lion", new Vector3(-16, 0, -32), 5, 40);
        Kit(parent, "../poly_by_google/zebra", new Vector3(18, 0, -30), 4.5f, -40);
        foreach (float x in new[] { -24f, -8f, 9f, 24f })
        {
            Kit(parent, "nature/tree_default", new Vector3(x, 0, -37), 5, 0);
            Kit(parent, "nature/tree_oak", new Vector3(x, 0, -7), 4, 0);
        }
    }

    /// <summary>A fenced park with a wheel, a coaster, stalls and an arched gate.</summary>
    private static void ThemePark(Node3D parent, Color accent)
    {
        Fence(parent, 56, 40, new Color("6a4a8a"));
        Arch(parent, accent);
        Wheel(parent, new Vector3(-15, 10.5f, -27), 9);
        VenuePieces.Build(parent, "built/coaster", new Vector3(13, 0, -30), 0, 26);
        Kit(parent, "coaster/stall-food", new Vector3(-18, 0, -9), 6, 0);
        Kit(parent, "coaster/stall-drinks", new Vector3(18, 0, -9), 6, 0);
        foreach (float x in new[] { -25f, 25f })
            Kit(parent, "coaster/tree-large", new Vector3(x, 0, -35), 5, 0);
    }

    /// <summary>A Ferris wheel facing the camera, with coloured cars on two legs.</summary>
    public static void Wheel(Node3D parent, Vector3 hub, float radius)
    {
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = radius - 0.35f, OuterRadius = radius },
            MaterialOverride = NeonCity.Glow(new Color("c58bff")),
            Position = hub,
            RotationDegrees = new Vector3(90, 0, 0),
        });
        string[] colours = { "ff5d5d", "ffd166", "4fd8c8", "7be07a", "6ab8ff", "ff7ab0", "f2f2f2", "ff9f43" };
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.Tau / 8;
            var out_ = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
            parent.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(radius, 0.15f, 0.15f) },
                MaterialOverride = Matte(Pale),
                Position = hub + out_ / 2,
                Rotation = new Vector3(0, 0, angle),
            });
            Box(parent, Vector3.One * radius * 0.22f, hub + out_ + new Vector3(0, -radius * 0.1f, 0.2f), Matte(new Color(colours[i])));
        }
        foreach (float side in new[] { -1f, 1f })
        {
            parent.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.4f, hub.Y * 1.1f, 0.4f) },
                MaterialOverride = Matte(Stone),
                Position = new Vector3(hub.X + side * hub.Y * 0.22f, hub.Y / 2, hub.Z - 0.5f),
                Rotation = new Vector3(0, 0, side * 0.4f),
            });
        }
    }

    /// <summary>Posts and a rail round a plot, with a gap at the gate.</summary>
    private static void Fence(Node3D parent, float width, float depth, Color colour)
    {
        var material = Matte(colour);
        float back = -1 - depth, half = width / 2;
        Box(parent, new Vector3(width, 0.25f, 0.25f), new Vector3(0, 1.5f, back), material);
        foreach (float side in new[] { -1f, 1f })
        {
            Box(parent, new Vector3(half - 3.5f, 0.25f, 0.25f), new Vector3(side * (half + 3.5f) / 2, 1.5f, -1), material);
            Box(parent, new Vector3(0.25f, 0.25f, depth), new Vector3(side * half, 1.5f, -1 - depth / 2), material);
            for (float z = -1; z >= back; z -= 4)
                Box(parent, new Vector3(0.4f, 1.8f, 0.4f), new Vector3(side * half, 0.9f, z), material);
        }
        for (float x = -half; x <= half; x += 4)
        {
            Box(parent, new Vector3(0.4f, 1.8f, 0.4f), new Vector3(x, 0.9f, back), material);
            if (Mathf.Abs(x) > 3.5f)
                Box(parent, new Vector3(0.4f, 1.8f, 0.4f), new Vector3(x, 0.9f, -1), material);
        }
    }

    /// <summary>A tall gateway over the door.</summary>
    private static void Arch(Node3D parent, Color accent)
    {
        foreach (float x in new[] { -4f, 4f })
            Box(parent, new Vector3(1.4f, 7, 1.4f), new Vector3(x, 3.5f, -1), Matte(Sand));
        Box(parent, new Vector3(10, 1.6f, 1), new Vector3(0, 7.6f, -1), NeonCity.Glow(accent));
    }
}
