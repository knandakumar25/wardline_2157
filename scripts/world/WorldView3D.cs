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
    /// <summary>Where the camera sits from the hero: the same as in missions, so the hero is as big here.</summary>
    private static readonly Vector3 CameraOffset = new(0, 12.5f, 9.9f);

    /// <summary>The 2D world being drawn.</summary>
    public NeoKyotoWorld World;

    private readonly Dictionary<WorldChunkView, Node3D> _chunks = new();
    private readonly Dictionary<Node2D, Node3D> _markers = new();
    private readonly Dictionary<WorldHostile, Drone> _drones = new();
    private Node3D _root, _hero, _bike;
    private float _drive;
    private (bool Car, int Paint)? _ridden;
    private readonly Dictionary<ParkedVehicle, Node3D> _parked = new();
    private Camera3D _camera;
    private Node3D _mate, _mateBody;
    private AnimationPlayer _mateAnimation;
    private string _mateOperative = "";
    private float _pull;
    private DirectionalLight3D _sun;
    private AnimationPlayer _animation;
    private string _operative = "";
    private Godot.Environment _environment;
    private CpuParticles3D _rain;
    private MeshInstance3D _clouds;
    // One material for every kerb, so the district's era can recolour them all at once.
    private readonly StandardMaterial3D _kerb = NeonCity.Glow(EraColour(DistrictEra.Aftermath));

    /// <summary>The weather now drawn.</summary>
    public WeatherState Weather { get; private set; }

    /// <summary>The kerb colour of a district: red while occupied, teal once freed, gold when liberated.</summary>
    public static Color EraColour(DistrictEra era) => era switch
    {
        DistrictEra.PreMission => new Color(0.7f, 0.18f, 0.22f),
        DistrictEra.Liberated => new Color(0.8f, 0.62f, 0.2f),
        _ => new Color(0.15f, 0.55f, 0.65f),
    };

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
        _bike = new Node3D { Name = "Vehicles" };
        _hero.AddChild(_bike);
        _environment = _root.GetChildren().OfType<WorldEnvironment>().First().Environment;
        _rain = Nature.Rain();
        _root.AddChild(_rain);
        _clouds = Nature.CloudShadows();
        _root.AddChild(_clouds);
        // This view covers the 2D picture, so stop drawing it. Physics and the HUD layers are unaffected.
        World.Visible = false;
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
        SyncPartner();
        Mirror(_chunks, World.GetChildren().OfType<WorldChunkView>().Where(v => !v.IsQueuedForDeletion()), BuildChunk);
        Mirror(_markers, World.Markers.Where(m => !m.IsQueuedForDeletion()), BuildMarker);
        SyncDrones(player);
        SyncParked();
        // Near a building the camera draws back, so that all of it shows.
        _pull = Mathf.MoveToward(_pull, NearVenue() ? 1f : 0f, (float)GetProcessDeltaTime() * 1.5f);
        float eased = Mathf.SmoothStep(0f, 1f, _pull);
        // And a little at the wheel, to see further ahead.
        _drive = Mathf.MoveToward(_drive, player.IsDriving ? 0.35f : 0f, (float)GetProcessDeltaTime());
        // With two playing, look between them and draw back as they separate.
        Vector3 between = _mate is { Visible: true } ? (_mate.Position - _hero.Position) / 2 : Vector3.Zero;
        float apart = Mathf.Clamp(between.Length() - 3, 0, 4) / 8;
        _camera.Position = _hero.Position + between + CameraOffset * (1f + apart + 0.9f * eased + _drive * (1f - eased));
        // Looking a little north as well puts the building in the middle of the view.
        _camera.LookAt(_hero.Position + between + new Vector3(0, 1, -4f * eased), Vector3.Up);
        bool day = WorldQuestRules.IsDay(World.WorldTimeMinutes);
        _sun.LightEnergy = day ? 1.3f : 0.45f;
        _sun.LightColor = day ? new Color(1.0f, 0.94f, 0.82f) : new Color(0.65f, 0.7f, 1.0f);
        _environment.AmbientLightColor = day ? new Color(0.75f, 0.8f, 0.95f) : new Color(0.45f, 0.45f, 0.75f);
        _environment.AmbientLightEnergy = day ? 0.55f : 0.3f;
        ((ShaderMaterial)_environment.Sky.SkyMaterial).SetShaderParameter("day", day ? 1f : 0f);
        _clouds.Position = _hero.Position with { Y = 0.3f };
        SyncSky();
    }

    /// <summary>Places player 2's model.</summary>
    private void SyncPartner()
    {
        WorldPartner partner = World.GetNodeOrNull<WorldPartner>("WorldPartner");
        if (partner is not { Visible: true })
        {
            if (_mate != null)
                _mate.Visible = false;
            return;
        }
        if (_mate == null)
        {
            _mate = new Node3D { Name = "Partner" };
            _root.AddChild(_mate);
            _mate.AddChild(new Label3D { Text = "P2", Position = Vector3.Up * 2.4f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 64, PixelSize = 0.006f, OutlineSize = 12 });
        }
        if (_mateOperative != partner.Operative)
        {
            _mateOperative = partner.Operative;
            _mateBody?.QueueFree();
            _mateBody = new Node3D();
            _mate.AddChild(_mateBody);
            _mateAnimation = CharacterModel.Add(_mateBody, StreetHero.ModelOf(partner.Operative));
        }
        _mate.Visible = true;
        _mate.Position = Ground(partner.Position);
        _mateBody.Rotation = new Vector3(partner.Air.Bend(_mateAnimation), -partner.Facing * Mathf.Pi / 4, 0);
        _mateBody.Position = Vector3.Up * partner.Air.Height;
        float speed = partner.Velocity.Length();
        string wanted = AirClip(partner.Air, _mateAnimation) ?? (partner.Attacking ? "attack-melee-right" : partner.Air.Airborne ? "jump"
            : speed < 1 ? "idle" : speed > 6 * ExplorationPlayer.PixelsPerMetre ? "sprint" : "walk");
        if (_mateAnimation.HasAnimation(wanted) && _mateAnimation.AssignedAnimation != wanted)
            _mateAnimation.Play(wanted);
    }

    /// <summary>Draws the weather the world clock gives and the era of the district the player is in.</summary>
    private void SyncSky()
    {
        Weather = World.CurrentWeather;
        _rain.Position = _hero.Position + Vector3.Up * 16;
        // A ship has no weather of its own.
        bool aboard = World.Definition.Id == "mothership";
        _rain.Emitting = !aboard && Weather is WeatherState.Rain or WeatherState.RegionalStorm;
        _clouds.Visible = !aboard;
        _environment.FogDensity = Weather switch { WeatherState.Fog => 0.03f, WeatherState.RegionalStorm => 0.018f, WeatherState.Rain => 0.01f, _ => 0.006f };
        _environment.FogLightColor = Weather == WeatherState.Fog ? new Color(0.3f, 0.33f, 0.4f) : new Color(0.12f, 0.05f, 0.2f);
        Color kerb = EraColour(DistrictState.DetermineEra(World.Definition.RegionAt(World.PositionMetres).Id, World.Progress));
        _kerb.AlbedoColor = kerb;
        _kerb.Emission = kerb;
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

    /// <summary>Stands the parked vehicles of the loaded ground at their places.</summary>
    private void SyncParked()
    {
        var live = _chunks.Keys.Where(view => IsInstanceValid(view))
            .SelectMany(view => World.Parking.In(view.City, view.Data.Address)).ToHashSet();
        foreach (ParkedVehicle gone in _parked.Keys.Where(v => !live.Contains(v)).ToList())
        {
            _parked[gone].QueueFree();
            _parked.Remove(gone);
        }
        foreach (ParkedVehicle vehicle in live.Where(v => !_parked.ContainsKey(v)))
        {
            MeshInstance3D node = VenuePieces.Vehicle(vehicle.Car, vehicle.Paint);
            node.Rotation = new Vector3(0, -vehicle.Facing * Mathf.Pi / 4, 0);
            _root.AddChild(node);
            _parked[vehicle] = node;
        }
        foreach (var (vehicle, node) in _parked)
            node.Position = Ground(World.CanvasOf(vehicle.At));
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
        float heading = -player.Facing * Mathf.Pi / 4;
        // Vehicles swing round to a new heading; people turn at once.
        _hero.Rotation = new Vector3(0, player.IsRidingBike ? Mathf.LerpAngle(_hero.Rotation.Y, heading, Mathf.Min(1f, 10f * (float)GetProcessDeltaTime())) : heading, 0);
        _bike.Visible = player.IsRidingBike;
        (bool, int)? ridden = player.IsRidingBike ? (player.IsDriving, player.Paint) : null;
        if (_ridden != ridden)
        {
            _ridden = ridden;
            foreach (Node child in _bike.GetChildren())
                child.QueueFree();
            if (ridden != null)
                _bike.AddChild(VenuePieces.Vehicle(player.IsDriving, player.Paint));
        }
        foreach (Node3D model in _hero.GetChildren().OfType<Node3D>().Where(c => c != _bike && !c.IsQueuedForDeletion()))
        {
            // The driver is inside the car; the rider sits on the motorbike.
            model.Visible = !player.IsDriving;
            model.Position = player.IsRidingBike ? new Vector3(0, 0.35f, -0.25f) : Vector3.Up * player.Air.Height;
            model.Rotation = new Vector3(player.Air.Bend(_animation), 0, 0);
        }
        float speed = player.Velocity.Length();
        string wanted = AirClip(player.Air, _animation) ?? (player.IsAttacking ? "attack-melee-right"
            : player.IsRidingBike ? "drive"
            : player.Air.Airborne ? "jump"
            : speed < 1 ? "idle"
            : speed > 6 * ExplorationPlayer.PixelsPerMetre ? "sprint" : "walk");
        // Compared with the assigned animation, so that one played once holds its last pose.
        if (_animation.HasAnimation(wanted) && _animation.AssignedAnimation != wanted)
            _animation.Play(wanted);
    }

    /// <summary>The animation of a ground pound or its landing, or null when there is neither.</summary>
    private static string AirClip(JumpArc air, AnimationPlayer animation) =>
        air.Pounding ? JumpArc.Clip(animation, "pound-fall", "crouch")
        : air.Recovering ? JumpArc.Clip(animation, "pound-land", "crouch") : null;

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
        var water = new SurfaceTool();
        water.Begin(Mesh.PrimitiveType.Triangles);
        bool anyWater = false;
        string biome = Landscape(view.City.Id, view.City.RegionAt(new WorldPoint(view.Data.Address.X * 128 + 64, view.Data.Address.Y * 128 + 64)).Biome);
        bool outdoors = view.Data.Address.Z == 0;
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                int kind = view.Data.Terrain[y * 16 + x];
                Color colour = kind == 0 && outdoors ? GroundColour(biome) : view.CellColour(kind);
                float left = x * Cell, top = y * Cell;
                Vector3[] corners = { new(left, 0, top), new(left + Cell, 0, top), new(left + Cell, 0, top + Cell), new(left, 0, top + Cell) };
                foreach (int i in new[] { 0, 1, 2, 0, 2, 3 })
                {
                    SurfaceTool target = kind == 2 ? water : surface;
                    anyWater |= kind == 2;
                    target.SetColor(colour);
                    target.SetNormal(Vector3.Up);
                    target.AddVertex(corners[i]);
                }
            }
        var paint = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1 };
        chunk.AddChild(new MeshInstance3D { Mesh = surface.Commit(), MaterialOverride = paint, Position = new Vector3(0, ChunkHeight, 0) });
        if (anyWater)
            chunk.AddChild(new MeshInstance3D { Mesh = water.Commit(), MaterialOverride = Nature.Water(), Position = new Vector3(0, ChunkHeight, 0) });
        if (outdoors)
        {
            // Nothing grows on a venue's ground: trees would stand in its walls and on its tracks.
            List<(string, Transform3D)> plants = Vegetation(view.Data, biome);
            double left = view.Data.Address.X * 128.0, top = view.Data.Address.Y * 128.0;
            foreach (Venue venue in VenueCatalog.In(view.City.Id))
                plants.RemoveAll(plant => Mathf.Abs(left + plant.Item2.Origin.X - venue.Door.X) < VenueFacade.Cleared(venue.Kind).Half
                    && top + plant.Item2.Origin.Z > venue.Door.Y - VenueFacade.Cleared(venue.Kind).Depth && top + plant.Item2.Origin.Z < venue.Door.Y + 2);
            Nature.Scatter(chunk, plants);
        }
        AddKerbs(chunk, view.Data.Terrain, _kerb);
        AddStreetFurniture(chunk, view.Data);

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

    /// <summary>
    /// What a district looks like outdoors. Most cities have one climate of their own; Los Angeles, and any
    /// city not listed, goes by the district's biome.
    /// </summary>
    public static string Landscape(string city, string biome) => city switch
    {
        "mothership" => "deck",
        "dubai" => "desert",
        "reykjavik" => "tundra",
        "honolulu" or "rio" or "mumbai" => "tropical",
        "luanda" or "sydney" or "beirut" => "coast",
        "kyoto" => "garden",
        _ => biome,
    };

    /// <summary>The colour of open ground: green where things grow, sand, snow or metal where they do not.</summary>
    public static Color GroundColour(string biome) => new(biome switch
    {
        "desert" => "b7935a",
        "solar" => "8a7349",
        "tundra" => "aab8c2",
        "deck" => "252a3d",
        "tropical" => "3d7f4c",
        "garden" => "4a7a45",
        "forest" => "2f6a3c",
        "highland" or "wetland" => "3f6e45",
        "mountain" => "566458",
        "coast" => "5d7f58",
        _ => "33503c",
    });

    /// <summary>
    /// The grass, trees, bushes, flowers and rocks of one chunk's open cells, chosen by district and by
    /// position so a chunk always looks the same. Trees keep back from roads.
    /// </summary>
    private static List<(string, Transform3D)> Vegetation(WorldChunkData data, string biome)
    {
        // The large things of a district, the small ones, and how many cells in ten get a large one.
        (string[] large, string[] small, int density) = biome switch
        {
            "forest" => (new[] { "tree_default", "tree_oak", "tree_detailed", "tree_pineRoundA" }, new[] { "grass_large", "plant_bush", "grass_leafs" }, 8),
            "highland" or "mountain" => (new[] { "tree_pineTallA", "tree_pineRoundA", "rock_largeA" }, new[] { "grass_large", "grass_leafs", "plant_bush" }, 6),
            "wetland" => (new[] { "tree_default", "plant_bushLarge" }, new[] { "grass_large", "grass_leafs", "lily_large" }, 3),
            "coast" => (new[] { "tree_palmTall", "tree_palmBend" }, new[] { "grass", "rock_smallA", "flower_yellowA" }, 2),
            "desert" or "solar" => (new[] { "cactus_tall", "rock_largeA" }, new[] { "rock_smallA", "grass" }, 1),
            "tropical" => (new[] { "tree_palmTall", "tree_palmBend", "tree_default" }, new[] { "plant_bushLarge", "grass_leafs", "flower_redA", "flower_yellowA" }, 4),
            "garden" => (new[] { "tree_detailed", "tree_oak", "rock_largeA" }, new[] { "plant_bush", "flower_purpleA", "flower_redA", "grass" }, 3),
            "tundra" => (new[] { "rock_largeA", "tree_pineRoundA" }, new[] { "rock_smallA" }, 1),
            _ => (new[] { "tree_default", "tree_oak" }, new[] { "grass", "plant_bush", "flower_redA", "flower_purpleA" }, 1),
        };
        var plants = new List<(string, Transform3D)>();
        // Nothing grows on a ship's deck.
        if (biome == "deck")
            return plants;
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                if (data.Terrain[y * 16 + x] != 0)
                    continue;
                bool road = false;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        road |= x + dx is >= 0 and < 16 && y + dy is >= 0 and < 16 && data.Terrain[(y + dy) * 16 + x + dx] == 1;
                for (int k = 0; k < 4; k++)
                {
                    long pick = System.Math.Abs((long)WorldGeneration.HashCell(data.Address.X * 48 + x * 3 + k, data.Address.Y * 16 + y, 31));
                    var at = new Vector3((x + 0.15f + pick % 71 / 100f) * Cell, 0, (y + 0.15f + pick / 71 % 71 / 100f) * Cell);
                    if (data.Props.Any(p => System.Math.Abs(p.X - at.X) < p.Width / 2 + 1.5 && System.Math.Abs(p.Y - at.Z) < p.Depth / 2 + 1.5))
                        continue;
                    if (k == 0 && !road && pick / 5041 % 10 < density)
                        plants.Add((large[pick / 7 % large.Length], Nature.At(at, 4.2f + pick % 3 * 0.7f, pick % 63 / 10f)));
                    else if (k > 0)
                        plants.Add((small[pick / 7 % small.Length], Nature.At(at, 4.5f, pick % 63 / 10f)));
                }
            }
        return plants;
    }

    /// <summary>A thin glowing kerb wherever a road cell meets open ground inside the chunk.</summary>
    private static void AddKerbs(Node3D chunk, byte[] terrain, Material glow)
    {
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

    /// <summary>
    /// Thin scenery on open cells beside a road, chosen from the cell's position so a chunk always looks the
    /// same. It has no collision, so nothing here is large enough to read as a wall.
    /// </summary>
    private static void AddStreetFurniture(Node3D chunk, WorldChunkData data)
    {
        for (int y = 1; y < 15; y++)
            for (int x = 1; x < 15; x++)
            {
                if (data.Terrain[y * 16 + x] != 0)
                    continue;
                int dx = data.Terrain[y * 16 + x - 1] == 1 ? -1 : data.Terrain[y * 16 + x + 1] == 1 ? 1 : 0;
                int dy = data.Terrain[(y - 1) * 16 + x] == 1 ? -1 : data.Terrain[(y + 1) * 16 + x] == 1 ? 1 : 0;
                if (dx == 0 && dy == 0)
                    continue;
                long pick = System.Math.Abs((long)WorldGeneration.HashCell(data.Address.X * 16 + x, data.Address.Y * 16 + y, data.Address.Z + 7));
                if (pick % 3 != 0 || data.Props.Any(p => System.Math.Abs(p.X - (x + 0.5) * Cell) < p.Width / 2 + 2 && System.Math.Abs(p.Y - (y + 0.5) * Cell) < p.Depth / 2 + 2))
                    continue;
                string model = (pick / 3 % 6) switch { 0 => "dumpster", 1 => "construction-barrier", 2 => "electricity-pole-single", 3 => "construction-cone", _ => "light-curved" };
                var at = new Vector3((x + 0.5f + dx * 0.3f) * Cell, 0, (y + 0.5f + dy * 0.3f) * Cell);
                // The lamp's arm is turned to hang over the road.
                NeonCity.Place(chunk, "city_roads/" + model, at, Mathf.RadToDeg(Mathf.Atan2(dx, dy))).Scale = Vector3.One * 4;
            }
    }

    /// <summary>A landmark's own shape, taken from its kind and varied by its id.</summary>
    private static void Monument(Node3D marker, Landmark landmark, Color colour)
    {
        var glow = NeonCity.Glow(colour);
        var stone = Matte(new Color("4a5268"));
        int variant = System.Math.Abs(landmark.Id);
        if (landmark.Kind == "architecture")
        {
            Building(marker, "city_commercial/building-skyscraper-" + "abcde"[variant % 5], new Vector3(0, 0, -1), 8, 12 + variant % 4, 6);
            foreach (float x in new[] { -5.5f, 5.5f })
                Building(marker, "city_commercial/low-detail-building-wide-" + "ab"[variant % 2], new Vector3(x, 0, 0), 3, 3.5f, 5);
            return;
        }
        if (landmark.Kind == "plaza")
        {
            marker.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 7, BottomRadius = 7, Height = 0.1f }, MaterialOverride = stone, Position = new Vector3(0, 0.05f, 0) });
            for (int i = 0; i < 6; i++)
                NeonCity.Place(marker, "city_roads/light-square", new Vector3(Mathf.Cos(i * Mathf.Tau / 6) * 6.4f, 0, Mathf.Sin(i * Mathf.Tau / 6) * 6.4f)).Scale = Vector3.One * 4;
            return;
        }
        // Scenic places: a ring of standing stones around a floating light.
        int stones = 5 + variant % 4;
        for (int i = 0; i < stones; i++)
        {
            var at = new Vector3(Mathf.Cos(i * Mathf.Tau / stones) * 5, 1.4f + i % 2 * 0.5f, Mathf.Sin(i * Mathf.Tau / stones) * 3.5f);
            marker.AddChild(Box(new Vector3(0.8f, at.Y * 2, 0.8f), at, stone));
            marker.AddChild(Box(new Vector3(0.9f, 0.15f, 0.9f), at with { Y = at.Y * 2 }, glow));
        }
        marker.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.7f, Height = 1.4f }, MaterialOverride = glow, Position = new Vector3(0, 4.5f, 0) });
    }

    /// <summary>A lit doorway for a building the player can use. It is open, as the spot can be walked through.</summary>
    private static void Doorway(Node3D marker, Color colour)
    {
        var frame = Matte(new Color("39405a"));
        foreach (float x in new[] { -1.4f, 1.4f })
        {
            marker.AddChild(Box(new Vector3(0.45f, 3.0f, 0.6f), new Vector3(x, 1.5f, 0), frame));
            marker.AddChild(Box(new Vector3(0.1f, 2.8f, 0.1f), new Vector3(x * 0.82f, 1.4f, 0.3f), NeonCity.Glow(colour)));
        }
        marker.AddChild(Box(new Vector3(3.6f, 0.5f, 0.8f), new Vector3(0, 3.1f, 0), frame));
        marker.AddChild(Box(new Vector3(2.3f, 0.12f, 0.1f), new Vector3(0, 2.8f, 0.45f), NeonCity.Glow(colour)));
    }

    /// <summary>True within sight of a venue's door.</summary>
    private bool NearVenue() =>
        VenueCatalog.In(World.Definition.Id).Any(venue => venue.Door.Distance(World.PositionMetres) < 45.0);

    /// <summary>A coloured beacon with its name, and a shape for landmarks and buildings.</summary>
    private Node3D BuildMarker(Node2D source)
    {
        var marker = new Node3D();
        Color colour = source.GetChildren().OfType<Polygon2D>().First().Color;
        Label label = source.GetChildren().OfType<Label>().First();
        marker.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.9f, BottomRadius = 0.9f, Height = 0.12f }, MaterialOverride = NeonCity.Glow(colour), Position = new Vector3(0, 0.1f, 0) });
        // Match the marker to its landmark or interior by where it stands.
        Vector2 canvas = source.Position;
        bool Here(WorldPoint p) => World.ProjectMetres(p).DistanceTo(canvas) < 1;
        Landmark landmark = World.Definition.Landmarks.FirstOrDefault(l => Here(l.Position) && label.Text == WorldText.GetText(l.Name));
        Venue venue = VenueCatalog.In(World.Definition.Id).FirstOrDefault(v => Here(v.Door) && label.Text == WorldText.GetText(v.Name));
        if (venue != null)
        {
            VenueFacade.Build(marker, venue);
            Doorway(marker, colour);
        }
        else if (landmark != null)
            Monument(marker, landmark, colour);
        else if (World.Definition.Content.Interiors.Any(i => Here(i.EntranceLocation) && label.Text == WorldText.GetText(i.Name)))
            Doorway(marker, colour);
        bool solid = landmark is { Kind: not "plaza" };
        // Places that share a spot stack their names instead of printing over each other.
        int stacked = _markers.Keys.Count(other => other.Position.DistanceTo(source.Position) < 8 * ExplorationPlayer.PixelsPerMetre);
        marker.AddChild(new Label3D
        {
            Text = label.Text,
            Font = GD.Load<Font>("res://assets/fonts/NotoSans-Regular.ttf"),
            Modulate = colour,
            OutlineSize = 16,
            FontSize = 64,
            PixelSize = 0.007f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            // A tower's name hangs in front of its door, where it stays on screen.
            Position = new Vector3(0, (solid && landmark.Kind != "architecture" ? 6 : 4.2f) + stacked * 1.3f, landmark?.Kind == "architecture" ? 4 : 0),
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
