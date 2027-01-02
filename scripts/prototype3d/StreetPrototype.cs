using Godot;

namespace Wardline;

/// <summary>
/// 3D prototype (owner, 2026-12-26): one street built from Kenney's CC0 city kits, seen from an angled
/// overhead camera, with a hero who walks, runs, dodges and strikes a practice robot. It is a trial of
/// the look and feel only and is not wired into the campaign, menus or saves.
/// </summary>
public partial class StreetPrototype : Node3D
{
    private const string Kit = "res://assets/3d/kenney/";

    /// <summary>Metres per Kenney city unit; one road tile is one unit.</summary>
    private const float Tile = 8.0f;

    /// <summary>Road tiles either side of the middle one.</summary>
    private const int HalfLength = 5;

    private static readonly Vector3 CameraOffset = new(0, 12.5f, 9.9f);

    /// <summary>The player's hero.</summary>
    public StreetHero Hero { get; private set; }

    /// <summary>The practice target.</summary>
    public PracticeRobot Robot { get; private set; }

    private Camera3D _camera;

    /// <summary>Builds the street, the light, the two characters, the camera and the controls hint.</summary>
    public override void _Ready()
    {
        InputActionDefaults.Initialize();
        // The campaign's menu hint bar does not belong on this screen.
        Global.Instance?.SetControlPromptVisible(false);
        BuildLight();
        BuildGround();
        BuildStreet();

        Robot = new PracticeRobot { Name = "Robot", Position = new Vector3(5, 0, 0) };
        AddChild(Robot);
        Hero = new StreetHero { Name = "Hero", Position = new Vector3(-2, 0, 0) };
        AddChild(Hero);

        _camera = new Camera3D { Fov = 40 };
        AddChild(_camera);
        _camera.Position = Hero.Position + CameraOffset;
        _camera.LookAt(Hero.Position + Vector3.Up, Vector3.Up);
        _camera.Current = true;

        var layer = new CanvasLayer();
        AddChild(layer);
        layer.AddChild(new Label
        {
            Position = new Vector2(16, 1040),
            Text = "3D prototype    Move: WASD / left stick    Run: Shift / press stick    "
                + "Attack: F, left click / B    Jump: Space / A    Dodge: V / right shoulder (in the air: ground pound)    Quit: Esc",
        });
    }

    /// <summary>Restores the menu hint bar.</summary>
    public override void _ExitTree() => Global.Instance?.SetControlPromptVisible(true);

    /// <summary>Keeps the camera over the hero at a fixed angle.</summary>
    public override void _Process(double delta) =>
        _camera.Position = _camera.Position.Lerp(Hero.Position + CameraOffset, 1.0f - Mathf.Exp(-8.0f * (float)delta));

    /// <summary>Escape leaves the prototype.</summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
            GetTree().Quit();
    }

    /// <summary>A low evening sun and a blue ambient sky, so the bright kit reads as night-time.</summary>
    private void BuildLight()
    {
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-50, -35, 0),
            LightColor = new Color(1.0f, 0.92f, 0.85f),
            LightEnergy = 0.55f,
            ShadowEnabled = true,
        });
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.04f, 0.04f, 0.1f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.6f, 0.65f, 0.85f),
                AmbientLightEnergy = 0.35f,
                GlowEnabled = true,
            },
        });
    }

    /// <summary>A flat floor under the whole street.</summary>
    private void BuildGround()
    {
        var floor = new StaticBody3D { Position = new Vector3(0, -0.5f, 0) };
        floor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(120, 1, 60) } });
        floor.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(120, 0.9f, 60) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.17f, 0.24f) },
        });
        AddChild(floor);
    }

    /// <summary>A straight road with a crossing, street lamps, barriers at both ends and a row of buildings each side.</summary>
    private void BuildStreet()
    {
        for (int i = -HalfLength; i <= HalfLength; i++)
            Place(i == 0 ? "city_roads/road-crossing" : "city_roads/road-straight", new Vector3(i * Tile, 0, 0), 0, false);

        for (int i = -HalfLength; i <= HalfLength; i += 2)
        {
            foreach (int side in new[] { -1, 1 })
            {
                var at = new Vector3(i * Tile + 2, 0, side * 3.4f);
                Place("city_roads/light-square", at, side < 0 ? 180 : 0, false);
                AddChild(new OmniLight3D
                {
                    Position = at + new Vector3(0, 4.3f, -side * 1.2f),
                    LightColor = side < 0 ? new Color(0.2f, 0.9f, 1.0f) : new Color(1.0f, 0.3f, 0.8f),
                    LightEnergy = 1.2f,
                    OmniRange = 7.0f,
                });
            }
        }

        // The near row stays low so it never hides the hero from the overhead camera.
        string[] far = { "building-a", "building-skyscraper-a", "building-c", "building-e", "building-skyscraper-c" };
        string[] near = { "low-detail-building-a", "low-detail-building-b", "low-detail-building-c" };
        for (int i = -HalfLength; i <= HalfLength; i++)
        {
            Place("city_commercial/" + far[(i + HalfLength) % far.Length], new Vector3(i * Tile, 0, -Tile), 0, true);
            Node3D low = Place("city_commercial/" + near[(i + HalfLength) % near.Length], new Vector3(i * Tile, 0, Tile + 2), 180, true);
            low.Scale = new Vector3(Tile, Tile * 0.3f, Tile);
        }

        foreach (int end in new[] { -1, 1 })
        {
            for (int k = -1; k <= 1; k++)
                Place("city_roads/construction-barrier", new Vector3(end * HalfLength * Tile, 0, k * 2.0f), 90, false);
            var wall = new StaticBody3D { Position = new Vector3(end * (HalfLength * Tile + 1), 1, 0) };
            wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1, 2, 24) } });
            AddChild(wall);
        }
    }

    /// <summary>Adds one scaled kit model; a solid one also gets a box collider matching its bounds.</summary>
    private Node3D Place(string model, Vector3 position, float yawDegrees, bool solid)
    {
        var node = GD.Load<PackedScene>(Kit + model + ".glb").Instantiate<Node3D>();
        node.Position = position;
        node.RotationDegrees = new Vector3(0, yawDegrees, 0);
        node.Scale = Vector3.One * Tile;
        AddChild(node);
        if (solid)
        {
            Aabb box = Bounds(node);
            var body = new StaticBody3D { Position = position + new Vector3(0, 1.5f, 0) };
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(box.Size.X * Tile, 3, box.Size.Z * Tile) } });
            AddChild(body);
        }
        return node;
    }

    /// <summary>The combined bounds of a model's meshes, in the model's own units.</summary>
    private static Aabb Bounds(Node3D model)
    {
        var total = new Aabb();
        bool first = true;
        foreach (Node child in model.FindChildren("*", nameof(MeshInstance3D), true, false))
        {
            var mesh = (MeshInstance3D)child;
            Aabb box = mesh.Transform * mesh.GetAabb();
            total = first ? box : total.Merge(box);
            first = false;
        }
        return total;
    }
}
