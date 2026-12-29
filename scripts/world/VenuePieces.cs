using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Things the kits do not have, built from shapes so that each looks like what it is named: aircraft,
/// seating, boards, a ticket booth, a survey drone, a roller coaster and the car and motorbike. A prop or exhibit asks for one
/// with the model name "built/...". Each faces +Z and stands on the ground.
/// </summary>
public static class VenuePieces
{
    /// <summary>The model name prefix that means a piece built here.</summary>
    public const string Prefix = "built/";

    private static readonly Color Steel = new("8c94a3"), DarkSteel = new("343b4a"), White = new("e8ebf0"),
        Glass = new("1a2740"), Red = new("a32632"), Wood = new("8a6a42");

    /// <summary>Stands a named piece at a point, turned by degrees, and returns the ground it covers.</summary>
    public static Rect2 Build(Node3D parent, string model, Vector3 at, float degrees, float size = 0)
    {
        var piece = new Node3D { Position = at, RotationDegrees = new Vector3(0, degrees, 0) };
        parent.AddChild(piece);
        Vector2 ground = model[Prefix.Length..] switch
        {
            "airliner" => Airliner(piece, size > 0 ? size : 13, false),
            "cargoplane" => Airliner(piece, size > 0 ? size : 13, true),
            "gateseats" => GateSeats(piece),
            "theaterseats" => TheaterSeats(piece),
            "directory" => Board(piece, new Color("10263a"), new[] { "6ab8ff", "e8ebf0", "e8ebf0", "ff7ab0", "e8ebf0" }),
            "priceboard" => Board(piece, new Color("1f3a2c"), new[] { "e8f0e8", "ffd166", "e8f0e8", "ffd166" }),
            "manifest" => Board(piece, new Color("2a2118"), new[] { "f0e6d0", "f0e6d0", "4fd8c8", "f0e6d0", "f0e6d0" }),
            "posters" => Posters(piece),
            "spotlight" => Spotlight(piece),
            "drone" => Drone(piece),
            "ticketbooth" => TicketBooth(piece),
            "coaster" => Coaster(piece, size > 0 ? size : 24),
            "crates" => Crates(piece),
            "baggagecart" => BaggageCart(piece),
            _ => throw new ArgumentException($"Unknown piece {model}"),
        };
        if (Mathf.Abs(Mathf.PosMod(degrees, 180) - 90) < 45)
            ground = new Vector2(ground.Y, ground.X);
        return new Rect2(at.X - ground.X / 2, at.Z - ground.Y / 2, ground.X, ground.Y);
    }

    /// <summary>A plain box.</summary>
    private static MeshInstance3D Box(Node3D parent, Vector3 size, Vector3 at, Color colour, Vector3 degrees = default) =>
        Shape(parent, new BoxMesh { Size = size }, at, colour, degrees);

    /// <summary>A cylinder, upright unless turned.</summary>
    private static MeshInstance3D Rod(Node3D parent, float radius, float length, Vector3 at, Color colour, Vector3 degrees = default) =>
        Shape(parent, new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = length }, at, colour, degrees);

    /// <summary>Any mesh in one colour.</summary>
    private static MeshInstance3D Shape(Node3D parent, Mesh mesh, Vector3 at, Color colour, Vector3 degrees = default)
    {
        var instance = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = colour, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
            Position = at,
            RotationDegrees = degrees,
        };
        parent.AddChild(instance);
        return instance;
    }

    /// <summary>A flat plate of a convex outline, given thickness along the third axis: wings and fins.</summary>
    private static void Plate(Node3D parent, Vector3[] outline, Vector3 thickness, Color colour)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 half = thickness / 2;
        Vector3[] top = outline.Select(p => p + half).ToArray(), bottom = outline.Select(p => p - half).ToArray();
        void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            tool.AddVertex(a);
            tool.AddVertex(b);
            tool.AddVertex(c);
        }
        for (int i = 1; i < outline.Length - 1; i++)
        {
            Triangle(top[0], top[i], top[i + 1]);
            Triangle(bottom[0], bottom[i + 1], bottom[i]);
        }
        for (int i = 0; i < outline.Length; i++)
        {
            int next = (i + 1) % outline.Length;
            Triangle(top[i], bottom[i], bottom[next]);
            Triangle(top[i], bottom[next], top[next]);
        }
        tool.GenerateNormals();
        Shape(parent, tool.Commit(), Vector3.Zero, colour);
    }

    /// <summary>
    /// A jet airliner on its wheels, nose towards +X: swept wings with engines, a tail fin, tailplane,
    /// cockpit glass and a row of windows. The freighter is stouter, with high wings and a cargo door.
    /// </summary>
    private static Vector2 Airliner(Node3D parent, float length, bool cargo)
    {
        float radius = length * (cargo ? 0.085f : 0.065f), high = radius + length * 0.06f, half = length / 2;
        Color stripe = cargo ? new Color("d08a2a") : new Color("2f6fd0");
        float body = length * 0.72f;
        Rod(parent, radius, body, new Vector3(0, high, 0), White, new Vector3(0, 0, 90));
        Shape(parent, new SphereMesh { Radius = radius, Height = radius * 2 }, new Vector3(body / 2, high, 0), White).Scale = new Vector3(1.7f, 1, 1);
        Shape(parent, new CylinderMesh { TopRadius = radius * 0.25f, BottomRadius = radius, Height = length * 0.2f },
            new Vector3(-body / 2 - length * 0.1f, high + radius * 0.2f, 0), White, new Vector3(0, 0, 90));
        Box(parent, new Vector3(radius * 0.7f, radius * 0.35f, radius * 1.3f), new Vector3(body / 2 + radius * 0.7f, high + radius * 0.6f, 0), Glass, new Vector3(0, 0, -28));
        foreach (float side in new[] { -1f, 1f })
        {
            Box(parent, new Vector3(body, radius * 0.18f, 0.04f), new Vector3(0, high - radius * 0.12f, side * radius * 1.0f), stripe);
            for (float x = -body / 2 + 0.3f; !cargo && x < body / 2 - 0.2f; x += radius * 0.55f)
                Box(parent, new Vector3(radius * 0.22f, radius * 0.28f, 0.04f), new Vector3(x, high + radius * 0.28f, side * radius * 0.98f), Glass);
            float wingY = cargo ? high + radius * 0.75f : high - radius * 0.35f, span = length * 0.47f;
            Plate(parent, new[]
            {
                new Vector3(length * 0.1f, wingY, side * radius * 0.6f), new Vector3(-length * 0.12f, wingY, side * radius * 0.6f),
                new Vector3(-length * 0.21f, wingY + 0.15f, side * span), new Vector3(-length * 0.14f, wingY + 0.15f, side * span),
            }, new Vector3(0, length * 0.01f, 0), Steel);
            var engine = new Vector3(length * 0.02f, wingY - radius * 0.5f, side * length * 0.17f);
            Rod(parent, radius * 0.42f, length * 0.13f, engine, White, new Vector3(0, 0, 90));
            Rod(parent, radius * 0.33f, 0.06f, engine + new Vector3(length * 0.066f, 0, 0), DarkSteel, new Vector3(0, 0, 90));
            Plate(parent, new[]
            {
                new Vector3(-half * 0.68f, high + radius * 0.3f, side * radius * 0.4f), new Vector3(-half * 0.94f, high + radius * 0.3f, side * radius * 0.3f),
                new Vector3(-half * 1.04f, high + radius * 0.4f, side * length * 0.18f), new Vector3(-half * 0.94f, high + radius * 0.4f, side * length * 0.18f),
            }, new Vector3(0, length * 0.008f, 0), Steel);
            Gear(parent, new Vector3(-length * 0.04f, 0, side * radius * 0.9f), high, radius);
        }
        Plate(parent, new[]
        {
            new Vector3(-half * 0.55f, high + radius * 0.8f, 0), new Vector3(-half * 0.92f, high + radius * 0.6f, 0),
            new Vector3(-half * 1.06f, high + radius + length * 0.17f, 0), new Vector3(-half * 0.9f, high + radius + length * 0.17f, 0),
        }, new Vector3(0, 0, length * 0.012f), stripe);
        Gear(parent, new Vector3(half * 0.6f, 0, 0), high, radius);
        if (cargo)
            Box(parent, new Vector3(length * 0.14f, radius * 1.1f, 0.06f), new Vector3(-length * 0.18f, high - radius * 0.1f, radius * 1.0f), DarkSteel);
        return new Vector2(length * 1.05f, length * 0.95f);
    }

    /// <summary>A landing-gear leg and wheel under the fuselage.</summary>
    private static void Gear(Node3D parent, Vector3 at, float high, float radius)
    {
        float wheel = radius * 0.35f;
        Rod(parent, radius * 0.08f, high - wheel, new Vector3(at.X, (high - wheel) / 2 + wheel, at.Z), Steel);
        Rod(parent, wheel, radius * 0.25f, new Vector3(at.X, wheel, at.Z), DarkSteel, new Vector3(90, 0, 0));
    }

    /// <summary>The paints a parked car or motorbike comes in.</summary>
    private static readonly Color[] Paints =
        { new("2f7fd0"), new("c8323c"), new("e8e8ec"), new("2f9e6a"), new("e0a526"), new("30343f") };

    private static readonly Dictionary<(bool Car, int Paint), ArrayMesh> VehicleMeshes = new();

    /// <summary>
    /// A car or motorbike, nose towards +Z. Hundreds stand along the streets, so each kind and paint is built
    /// once and its parts are joined into one mesh with a surface for each colour.
    /// </summary>
    public static MeshInstance3D Vehicle(bool car, int paint)
    {
        paint %= Paints.Length;
        if (!VehicleMeshes.TryGetValue((car, paint), out ArrayMesh mesh))
        {
            var parts = new Node3D();
            if (car)
                Car(parts, Paints[paint]);
            else
                Motorbike(parts, Paints[paint]);
            mesh = new ArrayMesh();
            foreach (var colour in parts.GetChildren().OfType<MeshInstance3D>().GroupBy(part => part.MaterialOverride is StandardMaterial3D m
                ? (m.AlbedoColor, m.EmissionEnabled) : (Colors.White, false)))
            {
                var surface = new SurfaceTool();
                surface.Begin(Mesh.PrimitiveType.Triangles);
                // Corner by corner: the solids list their corners by number and the plates do not.
                foreach (MeshInstance3D part in colour)
                {
                    Godot.Collections.Array arrays = part.Mesh.SurfaceGetArrays(0);
                    Vector3[] corners = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                    int[] order = arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.Nil
                        ? Enumerable.Range(0, corners.Length).ToArray() : arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                    foreach (int i in order)
                    {
                        surface.SetNormal(part.Transform.Basis * normals[i]);
                        surface.AddVertex(part.Transform * corners[i]);
                    }
                }
                surface.SetMaterial(colour.First().MaterialOverride);
                surface.Commit(mesh);
            }
            parts.Free();
            VehicleMeshes[(car, paint)] = mesh;
        }
        return new MeshInstance3D { Mesh = mesh };
    }

    /// <summary>A four-door saloon car, nose towards +Z: body, glazed cabin, four wheels, lamps and bumpers.</summary>
    private static void Car(Node3D parent, Color paint)
    {
        // A side outline, given the car's width.
        void Side(float width, Color colour, params (float Z, float Y)[] outline) =>
            Plate(parent, outline.Select(p => new Vector3(0, p.Y, p.Z)).ToArray(), new Vector3(width, 0, 0), colour);
        Side(1.9f, paint, (-2.2f, 0.4f), (-2.2f, 0.95f), (-1.5f, 1.05f), (0.9f, 1.05f), (2.2f, 0.8f), (2.2f, 0.4f));
        Side(1.72f, paint, (-1.45f, 1.05f), (-0.95f, 1.66f), (0.35f, 1.66f), (1.1f, 1.05f));
        // Windows, standing just proud of the cabin, with a pillar between them.
        Side(1.76f, Glass, (-1.22f, 1.12f), (-0.87f, 1.55f), (0.3f, 1.55f), (0.84f, 1.12f));
        Box(parent, new Vector3(1.78f, 0.5f, 0.09f), new Vector3(0, 1.34f, -0.3f), paint);
        Box(parent, new Vector3(1.55f, 0.05f, 0.82f), new Vector3(0, 1.38f, 0.74f), Glass, new Vector3(39, 0, 0));
        Box(parent, new Vector3(1.55f, 0.05f, 0.64f), new Vector3(0, 1.37f, -1.22f), Glass, new Vector3(-51, 0, 0));
        foreach (float x in new[] { -0.9f, 0.9f })
        {
            foreach (float z in new[] { -1.45f, 1.45f })
            {
                Rod(parent, 0.42f, 0.3f, new Vector3(x, 0.42f, z), new Color("15171c"), new Vector3(0, 0, 90));
                Rod(parent, 0.2f, 0.32f, new Vector3(x, 0.42f, z), Steel, new Vector3(0, 0, 90));
            }
            Box(parent, new Vector3(0.22f, 0.12f, 0.18f), new Vector3(x * 1.16f, 1.12f, 0.85f), paint);
            Lamp(parent, new Vector3(x * 0.72f, 0.7f, 2.22f), new Color("fff6d0"));
            Lamp(parent, new Vector3(x * 0.72f, 0.75f, -2.22f), new Color("ff3b30"));
        }
        foreach (float z in new[] { -2.2f, 2.2f })
            Box(parent, new Vector3(1.94f, 0.22f, 0.14f), new Vector3(0, 0.45f, z), DarkSteel);
        Box(parent, new Vector3(0.8f, 0.2f, 0.05f), new Vector3(0, 0.66f, 2.22f), DarkSteel);
    }

    /// <summary>A motorbike, nose towards +Z, its seat 0.85 m up.</summary>
    private static void Motorbike(Node3D parent, Color paint)
    {
        foreach (float z in new[] { -0.75f, 0.75f })
        {
            Rod(parent, 0.38f, 0.18f, new Vector3(0, 0.38f, z), new Color("15171c"), new Vector3(0, 0, 90));
            Rod(parent, 0.2f, 0.2f, new Vector3(0, 0.38f, z), Steel, new Vector3(0, 0, 90));
        }
        Box(parent, new Vector3(0.3f, 0.32f, 0.75f), new Vector3(0, 0.5f, 0), DarkSteel);
        Box(parent, new Vector3(0.42f, 0.3f, 0.55f), new Vector3(0, 0.85f, 0.22f), paint, new Vector3(-8, 0, 0));
        Box(parent, new Vector3(0.34f, 0.12f, 0.75f), new Vector3(0, 0.78f, -0.4f), new Color("1b1d22"));
        Box(parent, new Vector3(0.3f, 0.14f, 0.4f), new Vector3(0, 0.78f, -0.92f), paint, new Vector3(14, 0, 0));
        foreach (float x in new[] { -0.13f, 0.13f })
            Box(parent, new Vector3(0.07f, 0.95f, 0.07f), new Vector3(x, 0.76f, 0.63f), Steel, new Vector3(-22, 0, 0));
        Rod(parent, 0.04f, 0.85f, new Vector3(0, 1.22f, 0.46f), DarkSteel, new Vector3(0, 0, 90));
        Box(parent, new Vector3(0.34f, 0.3f, 0.2f), new Vector3(0, 1.02f, 0.68f), paint);
        Lamp(parent, new Vector3(0, 1.02f, 0.8f), new Color("fff6d0"));
        Lamp(parent, new Vector3(0, 0.82f, -1.14f), new Color("ff3b30"));
        Rod(parent, 0.07f, 0.8f, new Vector3(0.2f, 0.38f, -0.5f), Steel, new Vector3(90, 0, 0));
    }

    /// <summary>A small lit lamp.</summary>
    private static void Lamp(Node3D parent, Vector3 at, Color colour) =>
        Box(parent, new Vector3(0.3f, 0.16f, 0.06f), at, colour).MaterialOverride = NeonCity.Glow(colour);

    /// <summary>A bank of four joined departure-gate seats on a steel beam.</summary>
    private static Vector2 GateSeats(Node3D parent)
    {
        parent.Scale = Vector3.One * 1.3f;
        var pad = new Color("2b5c8a");
        Box(parent, new Vector3(3.3f, 0.1f, 0.12f), new Vector3(0, 0.4f, 0), DarkSteel);
        foreach (float x in new[] { -1.4f, 1.4f })
        {
            Box(parent, new Vector3(0.1f, 0.4f, 0.1f), new Vector3(x, 0.2f, 0), DarkSteel);
            Box(parent, new Vector3(0.14f, 0.05f, 0.8f), new Vector3(x, 0.03f, 0), DarkSteel);
        }
        for (int i = 0; i < 4; i++)
        {
            float x = -1.2f + i * 0.8f;
            Box(parent, new Vector3(0.68f, 0.12f, 0.62f), new Vector3(x, 0.52f, 0.04f), pad);
            Box(parent, new Vector3(0.68f, 0.72f, 0.1f), new Vector3(x, 0.96f, -0.3f), pad, new Vector3(-10, 0, 0));
        }
        for (int i = 0; i <= 4; i++)
            Box(parent, new Vector3(0.07f, 0.07f, 0.55f), new Vector3(-1.6f + i * 0.8f, 0.76f, 0), Steel);
        return new Vector2(4.3f, 1.2f);
    }

    /// <summary>A row of six red tip-up theater seats, facing -Z towards the stage.</summary>
    private static Vector2 TheaterSeats(Node3D parent)
    {
        for (int i = 0; i < 6; i++)
        {
            float x = -3 + i * 1.2f;
            Box(parent, new Vector3(0.9f, 0.18f, 0.75f), new Vector3(x, 0.55f, 0), Red);
            Box(parent, new Vector3(0.95f, 0.95f, 0.2f), new Vector3(x, 1.0f, 0.42f), Red.Darkened(0.12f), new Vector3(8, 0, 0));
            Box(parent, new Vector3(0.16f, 0.5f, 0.16f), new Vector3(x, 0.25f, 0.1f), DarkSteel);
        }
        for (int i = 0; i <= 6; i++)
        {
            Box(parent, new Vector3(0.14f, 0.1f, 0.85f), new Vector3(-3.6f + i * 1.2f, 0.82f, 0.05f), Wood);
            Box(parent, new Vector3(0.1f, 0.8f, 0.7f), new Vector3(-3.6f + i * 1.2f, 0.4f, 0.08f), DarkSteel);
        }
        return new Vector2(7.3f, 1.1f);
    }

    /// <summary>A standing board with a frame, two posts and lines of writing.</summary>
    private static Vector2 Board(Node3D parent, Color face, string[] lines)
    {
        foreach (float x in new[] { -1.3f, 1.3f })
            Box(parent, new Vector3(0.14f, 2.6f, 0.14f), new Vector3(x, 1.3f, 0), DarkSteel);
        Box(parent, new Vector3(2.9f, 1.8f, 0.12f), new Vector3(0, 1.75f, 0), Wood);
        Box(parent, new Vector3(2.6f, 1.55f, 0.04f), new Vector3(0, 1.75f, 0.07f), face);
        for (int i = 0; i < lines.Length; i++)
        {
            float width = 2.2f - i * 0.37f % 0.8f;
            Box(parent, new Vector3(width, 0.09f, 0.03f), new Vector3((width - 2.2f) / 2, 2.35f - i * 0.28f, 0.1f), new Color(lines[i]));
        }
        return new Vector2(2.9f, 0.3f);
    }

    /// <summary>A wall panel of overlapping play posters, each with a picture and title bar.</summary>
    private static Vector2 Posters(Node3D parent)
    {
        Box(parent, new Vector3(5.4f, 2.6f, 0.1f), new Vector3(0, 1.7f, 0), new Color("5a4030"));
        string[] colours = { "d8c48a", "4f8a9a", "c25a4a" };
        for (int i = 0; i < 3; i++)
        {
            float x = -1.7f + i * 1.7f, tilt = (i - 1) * 3;
            Box(parent, new Vector3(1.4f, 2.0f, 0.03f), new Vector3(x, 1.7f, 0.07f + i * 0.005f), new Color(colours[i]), new Vector3(0, 0, tilt));
            Rod(parent, 0.4f, 0.03f, new Vector3(x, 1.95f, 0.1f), new Color("2a2230"), new Vector3(90, 0, 0));
            Box(parent, new Vector3(1.1f, 0.18f, 0.03f), new Vector3(x, 1.15f, 0.11f), White, new Vector3(0, 0, tilt));
            Box(parent, new Vector3(0.8f, 0.08f, 0.03f), new Vector3(x, 0.9f, 0.11f), new Color("2a2230"), new Vector3(0, 0, tilt));
        }
        return new Vector2(5.4f, 0.3f);
    }

    /// <summary>A stage spotlight on a tripod, its lens lit.</summary>
    private static Vector2 Spotlight(Node3D parent)
    {
        for (int i = 0; i < 3; i++)
        {
            var leg = new Node3D { RotationDegrees = new Vector3(0, i * 120, 0) };
            parent.AddChild(leg);
            Rod(leg, 0.04f, 1.0f, new Vector3(0, 0.45f, 0.25f), DarkSteel, new Vector3(-30, 0, 0));
        }
        Rod(parent, 0.05f, 1.2f, new Vector3(0, 1.4f, 0), Steel);
        var lamp = new Node3D { Position = new Vector3(0, 2.1f, 0), RotationDegrees = new Vector3(0, 60, 0) };
        parent.AddChild(lamp);
        Rod(lamp, 0.35f, 0.8f, Vector3.Zero, DarkSteel, new Vector3(100, 0, 0));
        Rod(lamp, 0.3f, 0.04f, new Vector3(0, -0.07f, 0.42f), Colors.White, new Vector3(100, 0, 0)).MaterialOverride = NeonCity.Glow(new Color("fff2c8"));
        return new Vector2(1, 1);
    }

    /// <summary>A four-rotor survey drone with a camera eye, resting on short legs.</summary>
    private static Vector2 Drone(Node3D parent)
    {
        Shape(parent, new SphereMesh { Radius = 0.35f, Height = 0.4f }, new Vector3(0, 0.4f, 0), DarkSteel);
        Shape(parent, new SphereMesh { Radius = 0.12f, Height = 0.24f }, new Vector3(0, 0.26f, 0.25f), Glass);
        Shape(parent, new SphereMesh { Radius = 0.05f, Height = 0.1f }, new Vector3(0, 0.26f, 0.37f), Red).MaterialOverride = NeonCity.Glow(new Color("ff3b30"));
        foreach (float angle in new[] { 45f, 135f, 225f, 315f })
        {
            var arm = new Node3D { RotationDegrees = new Vector3(0, angle, 0) };
            parent.AddChild(arm);
            Box(arm, new Vector3(0.09f, 0.07f, 0.75f), new Vector3(0, 0.45f, 0.45f), Steel);
            Rod(arm, 0.07f, 0.14f, new Vector3(0, 0.52f, 0.82f), DarkSteel);
            Box(arm, new Vector3(0.62f, 0.015f, 0.07f), new Vector3(0, 0.6f, 0.82f), White, new Vector3(0, angle * 0.7f, 0));
        }
        foreach (float x in new[] { -0.22f, 0.22f })
        {
            Box(parent, new Vector3(0.04f, 0.3f, 0.04f), new Vector3(x, 0.15f, -0.1f), Steel);
            Box(parent, new Vector3(0.05f, 0.04f, 0.6f), new Vector3(x, 0.02f, 0), Steel);
        }
        return new Vector2(1.6f, 1.6f);
    }

    /// <summary>A ticket booth: counter, window with its shutter down, a sign and a canopy.</summary>
    private static Vector2 TicketBooth(Node3D parent)
    {
        var shell = new Color("3f5a70");
        Box(parent, new Vector3(5, 1.1f, 1.2f), new Vector3(0, 0.55f, 0), shell);
        Box(parent, new Vector3(5.2f, 0.12f, 1.6f), new Vector3(0, 1.16f, 0.1f), Wood);
        foreach (float x in new[] { -2.4f, 0, 2.4f })
            Box(parent, new Vector3(0.2f, 1.6f, 1.2f), new Vector3(x, 2.0f, 0), shell);
        foreach (float x in new[] { -1.2f, 1.2f })
        {
            Box(parent, new Vector3(2.2f, 1.5f, 0.06f), new Vector3(x, 1.97f, 0.2f), Glass);
            for (float y = 1.35f; y < 2.7f; y += 0.22f)
                Box(parent, new Vector3(2.2f, 0.16f, 0.05f), new Vector3(x, y, x < 0 ? 0.26f : 0.1f), Steel);
        }
        Box(parent, new Vector3(1.4f, 0.5f, 0.04f), new Vector3(-1.2f, 2.0f, 0.32f), White);
        Box(parent, new Vector3(5.4f, 0.35f, 1.8f), new Vector3(0, 3.0f, 0.2f), shell.Darkened(0.3f));
        Box(parent, new Vector3(3, 0.22f, 0.05f), new Vector3(0, 3.0f, 1.12f), White).MaterialOverride = NeonCity.Glow(new Color("4edee5"));
        return new Vector2(5.2f, 1.6f);
    }

    /// <summary>A roller coaster along X: two rails over hills on supports, with a train on the first climb.</summary>
    private static Vector2 Coaster(Node3D parent, float length)
    {
        var rail = new Color("d0413a");
        float half = length / 2;
        // Height of the track: low at both ends, a tall hill and then a smaller one.
        float Height(float x)
        {
            float t = (x + half) / length;
            return 0.7f + (t < 0.6f ? 3.6f * Mathf.Pow(Mathf.Sin(t / 0.6f * Mathf.Pi), 2) : 2.0f * Mathf.Pow(Mathf.Sin((t - 0.6f) / 0.4f * Mathf.Pi), 2));
        }
        const float step = 0.6f;
        int count = 0;
        for (float x = -half; x < half - 0.01f; x += step, count++)
        {
            float a = Height(x), b = Height(x + step);
            float pitch = Mathf.RadToDeg(Mathf.Atan2(b - a, step)), run = new Vector2(step, b - a).Length() + 0.03f;
            foreach (float z in new[] { -0.45f, 0.45f })
                Box(parent, new Vector3(run, 0.12f, 0.12f), new Vector3(x + step / 2, (a + b) / 2, z), rail, new Vector3(0, 0, pitch));
            Box(parent, new Vector3(0.12f, 0.07f, 1.1f), new Vector3(x, a - 0.05f, 0), DarkSteel, new Vector3(0, 0, pitch));
            if (count % 4 == 0)
            {
                foreach (float z in new[] { -0.45f, 0.45f })
                    Box(parent, new Vector3(0.14f, a, 0.14f), new Vector3(x, a / 2, z), White);
            }
        }
        string[] cars = { "ffd166", "4fd8c8", "6ab8ff" };
        for (int i = 0; i < cars.Length; i++)
        {
            float x = -half + length * 0.14f + i * 1.45f;
            float pitch = Mathf.RadToDeg(Mathf.Atan2(Height(x + 0.5f) - Height(x - 0.5f), 1));
            var car = new Node3D { Position = new Vector3(x, Height(x), 0), RotationDegrees = new Vector3(0, 0, pitch) };
            parent.AddChild(car);
            var paint = new Color(cars[i]);
            Box(car, new Vector3(1.25f, 0.3f, 1.05f), new Vector3(0, 0.32f, 0), paint);
            Box(car, new Vector3(0.2f, 0.75f, 1.05f), new Vector3(-0.52f, 0.75f, 0), paint);
            Box(car, new Vector3(0.3f, 0.35f, 1.05f), new Vector3(0.5f, 0.6f, 0), paint);
            foreach (float z in new[] { -0.45f, 0.45f })
            {
                foreach (float wheel in new[] { -0.4f, 0.4f })
                    Rod(car, 0.13f, 0.1f, new Vector3(wheel, 0.18f, z), DarkSteel, new Vector3(90, 0, 0));
            }
        }
        return new Vector2(length, 1.4f);
    }

    /// <summary>Wooden shipping crates on a pallet.</summary>
    private static Vector2 Crates(Node3D parent)
    {
        Box(parent, new Vector3(3.4f, 0.18f, 2.4f), new Vector3(0, 0.09f, 0), Wood.Darkened(0.35f));
        foreach (var (x, y, z) in new[] { (-0.85f, 0.93f, -0.4f), (0.85f, 0.93f, -0.3f), (-0.7f, 0.93f, 0.7f), (0f, 2.3f, -0.3f) })
        {
            float size = z > 0.5f ? 0.9f : 1.45f, at = z > 0.5f ? 0.63f : y;
            Box(parent, Vector3.One * size, new Vector3(x, at, z), Wood);
            foreach (float edge in new[] { -0.5f, 0.5f })
                Box(parent, new Vector3(size + 0.04f, 0.1f, size + 0.04f), new Vector3(x, at + edge * (size - 0.12f), z), Wood.Darkened(0.3f));
        }
        return new Vector2(3.4f, 2.4f);
    }

    /// <summary>An airport baggage cart loaded with suitcases.</summary>
    private static Vector2 BaggageCart(Node3D parent)
    {
        Box(parent, new Vector3(2.6f, 0.15f, 1.4f), new Vector3(0, 0.5f, 0), Steel);
        foreach (float x in new[] { -0.95f, 0.95f })
        {
            foreach (float z in new[] { -0.65f, 0.65f })
                Rod(parent, 0.25f, 0.18f, new Vector3(x, 0.25f, z), DarkSteel, new Vector3(90, 0, 0));
        }
        foreach (float x in new[] { -1.25f, 1.25f })
            Box(parent, new Vector3(0.08f, 0.9f, 1.4f), new Vector3(x, 0.98f, 0), Steel);
        Box(parent, new Vector3(1.0f, 0.06f, 0.06f), new Vector3(1.75f, 0.5f, 0), DarkSteel);
        string[] cases = { "a32632", "2f6fd0", "3a7a4a", "c98a2a", "5a3a6a" };
        for (int i = 0; i < cases.Length; i++)
            Box(parent, new Vector3(0.7f, 0.4f, 1.0f - i % 2 * 0.2f), new Vector3(-0.75f + i % 3 * 0.75f, 0.78f + i / 3 * 0.42f, 0), new Color(cases[i]));
        return new Vector2(3, 1.6f);
    }
}
