using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Draws the open world in 3D. The 2D scene underneath still runs movement, collision, quests, combat and
/// saving; this covers its picture and copies what it holds each frame: chunks, markers, the player and drones.
/// One unit is one world metre. The HUD and map sit on higher layers.
/// </summary>
public partial class WorldView3D : CanvasLayer
{
    private const float Cell = 8, ChunkHeight = 0.02f;
    private static readonly Vector3 CameraOffset = new(0, 30, 23);

    /// <summary>The 2D world being drawn.</summary>
    public NeoKyotoWorld World;

    private readonly Dictionary<WorldChunkView, Node3D> _chunks = new();
    private readonly Dictionary<Node2D, Node3D> _markers = new();
    private readonly Dictionary<WorldHostile, Drone> _drones = new();
    private Node3D _root, _hero, _bike;
    private Camera3D _camera;
    private DirectionalLight3D _sun;
    private AnimationPlayer _animation;
    private string _operative = "";

    /// <summary>One drone's model, strike ring and health bar.</summary>
    private sealed record Drone(Node3D Node, Node3D Body, Node3D Ring, Node3D Bar);

    /// <summary>Chunks now drawn.</summary>
    public int ChunkCount => _chunks.Count;

    /// <summary>Markers now drawn.</summary>
    public int MarkerCount => _markers.Count;

    /// <summary>Drones now drawn.</summary>
    public int DroneCount => _drones.Count;

    /// <summary>Where the hero is drawn.</summary>
    public Vector3 HeroPosition => _hero.Position;

    /// <summary>A 2D canvas position on the 3D ground.</summary>
    public static Vector3 Ground(Vector2 canvas) =>
        new(canvas.X / ExplorationPlayer.PixelsPerMetre, 0, canvas.Y / (ExplorationPlayer.PixelsPerMetre * ExplorationPlayer.GroundAngle));

    /// <summary>Builds the viewport, night sky, camera and hero.</summary>
    public override void _Ready()
    {
        Name = "WorldView3D";
        Layer = 1;
        var screen = new SubViewportContainer { Stretch = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(screen);
        var viewport = new SubViewport { OwnWorld3D = true, HandleInputLocally = false };
        screen.AddChild(viewport);
        _root = new Node3D();
        viewport.AddChild(_root);
        NeonCity.Night(_root);
        _sun = _root.GetChildren().OfType<DirectionalLight3D>().First();
        _camera = new Camera3D { Fov = 40, Current = true };
        _root.AddChild(_camera);
        _hero = new Node3D { Name = "Hero" };
        _root.AddChild(_hero);
        _bike = new Node3D { Visible = false };
        _bike.AddChild(Box(new Vector3(0.35f, 0.4f, 2.0f), new Vector3(0, 0.45f, 0), NeonCity.Glow(new Color("4edee5"))));
        foreach (float z in new[] { -0.9f, 0.9f })
            _bike.AddChild(Box(new Vector3(0.2f, 0.7f, 0.7f), new Vector3(0, 0.35f, z), Matte(new Color("1b2433"))));
        _hero.AddChild(_bike);
        Sync();
    }

    /// <summary>Follows the 2D world.</summary>
    public override void _Process(double delta) => Sync();

    /// <summary>Copies the 2D world's current state into the 3D one.</summary>
    public void Sync()
    {
        ExplorationPlayer player = World.GetNodeOrNull<ExplorationPlayer>("ExplorationPlayer");
        if (player == null)
            return;
        SyncHero(player);
        Mirror(_chunks, World.GetChildren().OfType<WorldChunkView>().Where(v => !v.IsQueuedForDeletion()), BuildChunk);
        Mirror(_markers, World.Markers.Where(m => !m.IsQueuedForDeletion()), BuildMarker);
        SyncDrones(player);
        _camera.Position = _hero.Position + CameraOffset;
        _camera.LookAt(_hero.Position + Vector3.Up, Vector3.Up);
        _sun.LightEnergy = WorldQuestRules.IsDay(World.WorldTimeMinutes) ? 1.1f : 0.45f;
    }

    /// <summary>Keeps one 3D node per 2D source: adds new ones, drops gone ones and follows positions.</summary>
    private void Mirror<T>(Dictionary<T, Node3D> drawn, IEnumerable<T> sources, System.Func<T, Node3D> build) where T : Node2D
    {
        var live = sources.ToHashSet();
        foreach (T gone in drawn.Keys.Where(key => !live.Contains(key)).ToList())
        {
            drawn[gone].QueueFree();
            drawn.Remove(gone);
        }
        foreach (T source in live)
        {
            if (!drawn.TryGetValue(source, out Node3D node))
            {
                node = build(source);
                drawn[source] = node;
                _root.AddChild(node);
            }
            node.Position = Ground(source.Position);
        }
    }

    /// <summary>Places the hero, swaps the model with the operative and picks the animation.</summary>
    private void SyncHero(ExplorationPlayer player)
    {
        string active = OperativeRoster.Current.Active;
        if (_operative != active)
        {
            _operative = active;
            foreach (Node child in _hero.GetChildren().Where(c => c != _bike))
                child.QueueFree();
            _animation = CharacterModel.Add(_hero, StreetHero.ModelOf(active));
        }
        _hero.Position = Ground(player.Position);
        // Facing 0 is south, towards the camera, turning clockwise.
        _hero.Rotation = new Vector3(0, -player.Facing * Mathf.Pi / 4, 0);
        _bike.Visible = player.IsRidingBike;
        float speed = player.Velocity.Length();
        string wanted = player.IsAttacking ? "attack-melee-right"
            : player.IsRidingBike || speed < 1 ? "idle"
            : speed > 6 * ExplorationPlayer.PixelsPerMetre ? "sprint" : "walk";
        if (_animation.HasAnimation(wanted) && _animation.CurrentAnimation != wanted)
            _animation.Play(wanted);
    }

    /// <summary>Draws the drones the encounter controller holds, with their windup rings and health.</summary>
    private void SyncDrones(ExplorationPlayer player)
    {
        Node controller = World.GetNodeOrNull("WorldEncounters");
        var live = controller == null ? new HashSet<WorldHostile>()
            : controller.GetChildren().OfType<WorldHostile>().Where(h => !h.IsQueuedForDeletion() && h.Health > 0).ToHashSet();
        foreach (WorldHostile gone in _drones.Keys.Where(key => !live.Contains(key)).ToList())
        {
            _drones[gone].Node.QueueFree();
            _drones.Remove(gone);
        }
        foreach (WorldHostile hostile in live)
        {
            if (!_drones.TryGetValue(hostile, out Drone drone))
                _drones[hostile] = drone = BuildDrone();
            drone.Node.Position = Ground(hostile.Position);
            Vector3 to = _hero.Position - drone.Node.Position;
            drone.Body.Rotation = new Vector3(0, Mathf.Atan2(to.X, to.Z), 0);
            drone.Ring.Visible = hostile.WindingUp;
            drone.Bar.Scale = new Vector3((float)Mathf.Max(0.01, hostile.Health / WorldHostile.MaxHealth), 1, 1);
        }
    }

    /// <summary>A robot with a hidden strike ring as wide as its real reach.</summary>
    private Drone BuildDrone()
    {
        var node = new Node3D();
        var body = new Node3D();
        node.AddChild(body);
        AnimationPlayer animation = CharacterModel.Add(body, "character-robot");
        animation.Play("idle");
        float reach = (float)WorldHostile.AttackRange;
        var ring = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = reach - 0.12f, OuterRadius = reach }, MaterialOverride = NeonCity.Glow(new Color("ff3b30")), Position = new Vector3(0, 0.1f, 0), Visible = false };
        node.AddChild(ring);
        MeshInstance3D bar = Box(new Vector3(1.4f, 0.12f, 0.12f), new Vector3(0, 2.4f, 0), NeonCity.Glow(new Color("ff6b5e")));
        node.AddChild(bar);
        _root.AddChild(node);
        return new Drone(node, body, ring, bar);
    }

    /// <summary>Ground cells, water, routes, rail and props of one chunk.</summary>
    private Node3D BuildChunk(WorldChunkView view)
    {
        var chunk = new Node3D();
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                Color colour = view.CellColour(view.Data.Terrain[y * 16 + x]);
                float left = x * Cell, top = y * Cell;
                Vector3[] corners = { new(left, 0, top), new(left + Cell, 0, top), new(left + Cell, 0, top + Cell), new(left, 0, top + Cell) };
                foreach (int i in new[] { 0, 1, 2, 0, 2, 3 })
                {
                    surface.SetColor(colour);
                    surface.SetNormal(Vector3.Up);
                    surface.AddVertex(corners[i]);
                }
            }
        var paint = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1 };
        chunk.AddChild(new MeshInstance3D { Mesh = surface.Commit(), MaterialOverride = paint, Position = new Vector3(0, ChunkHeight, 0) });
        AddKerbs(chunk, view.Data.Terrain);

        foreach (WorldProp prop in view.Data.Props)
        {
            long pick = WorldGeneration.HashCell(view.Data.Address.X * 128 + (int)prop.X, view.Data.Address.Y * 128 + (int)prop.Y, view.Data.Address.Z);
            var at = new Vector3((float)prop.X, 0, (float)prop.Y);
            // Small rural props stay low; city blocks are kept short enough not to hide the street behind.
            float height = prop.Width >= 10 ? 4.5f + pick % 3 : 2.2f;
            Building(chunk, (prop.Width >= 10 ? "city_commercial/building-" : "city_commercial/low-detail-building-") + "abcdefghijklmn"[(int)(pick % 14)], at, (float)prop.Width, height, (float)prop.Depth);
        }

        double railY = view.City.RailY >= 0 ? view.City.RailY - view.Data.Address.Y * 128 : -1;
        if (view.Data.Address.Z == 0 && railY >= 0 && railY < 128)
            foreach (float offset in new[] { -1.2f, 1.2f })
                chunk.AddChild(Box(new Vector3(128, 0.15f, 0.25f), new Vector3(64, 0.15f, (float)railY + offset), Matte(new Color("b0b8bd"))));
        return chunk;
    }

    /// <summary>A thin glowing kerb wherever a road cell meets open ground inside the chunk.</summary>
    private static void AddKerbs(Node3D chunk, byte[] terrain)
    {
        var glow = NeonCity.Glow(new Color(0.15f, 0.55f, 0.65f));
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                if (terrain[y * 16 + x] != 1)
                    continue;
                foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx is < 0 or > 15 || ny is < 0 or > 15 || terrain[ny * 16 + nx] != 0)
                        continue;
                    var size = dx != 0 ? new Vector3(0.18f, 0.1f, Cell) : new Vector3(Cell, 0.1f, 0.18f);
                    chunk.AddChild(Box(size, new Vector3((x + 0.5f + dx * 0.5f) * Cell, 0.06f, (y + 0.5f + dy * 0.5f) * Cell), glow));
                }
            }
    }

    /// <summary>A coloured beacon with its name; a landmark with a footprint also gets a building.</summary>
    private Node3D BuildMarker(Node2D source)
    {
        var marker = new Node3D();
        Color colour = source.GetChildren().OfType<Polygon2D>().First().Color;
        Label label = source.GetChildren().OfType<Label>().First();
        marker.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.9f, BottomRadius = 0.9f, Height = 0.12f }, MaterialOverride = NeonCity.Glow(colour), Position = new Vector3(0, 0.1f, 0) });
        bool solid = source.GetChildren().OfType<StaticBody2D>().Any();
        if (solid)
            Building(marker, "city_commercial/building-skyscraper-" + "abcde"[(int)(Mathf.Abs(source.Position.X) % 5)], Vector3.Zero, 12, 9, 8);
        // Places that share a spot stack their names instead of printing over each other.
        int stacked = _markers.Keys.Count(other => other.Position.DistanceTo(source.Position) < 8 * ExplorationPlayer.PixelsPerMetre);
        marker.AddChild(new Label3D
        {
            Text = label.Text,
            Font = GD.Load<Font>(LocaleService.FontPath(TranslationServer.GetLocale())),
            Modulate = colour,
            OutlineSize = 16,
            FontSize = 64,
            PixelSize = 0.014f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Position = new Vector3(0, (solid ? 10.5f : 3.2f) + stacked * 1.3f, 0),
        });
        return marker;
    }

    /// <summary>Adds a kit model stretched to a footprint and height, standing on the ground.</summary>
    private static void Building(Node parent, string model, Vector3 position, float width, float height, float depth)
    {
        var node = GD.Load<PackedScene>($"res://assets/3d/kenney/{model}.glb").Instantiate<Node3D>();
        Aabb bounds = default;
        bool first = true;
        foreach (MeshInstance3D mesh in node.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>().Prepend(node as MeshInstance3D).Where(m => m != null))
        {
            Transform3D local = Transform3D.Identity;
            for (Node3D part = mesh; part != node; part = part.GetParent<Node3D>())
                local = part.Transform * local;
            Aabb box = local * mesh.GetAabb();
            bounds = first ? box : bounds.Merge(box);
            first = false;
        }
        var scale = new Vector3(width / bounds.Size.X, height / bounds.Size.Y, depth / bounds.Size.Z);
        node.Scale = scale;
        Vector3 centre = bounds.GetCenter();
        node.Position = position - new Vector3(centre.X * scale.X, bounds.Position.Y * scale.Y, centre.Z * scale.Z);
        parent.AddChild(node);
    }

    /// <summary>A box mesh.</summary>
    private static MeshInstance3D Box(Vector3 size, Vector3 position, Material material) =>
        new() { Mesh = new BoxMesh { Size = size }, MaterialOverride = material, Position = position };

    /// <summary>A plain material in one colour.</summary>
    private static StandardMaterial3D Matte(Color colour) => new() { AlbedoColor = colour };
}
