using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// The inside of one venue, drawn over the city while the player is in it: the room, its scenery and
/// people, and the operative walking around. The world decides what using a spot does.
/// </summary>
public partial class VenueInterior : CanvasLayer
{
    /// <summary>How close a spot must be to use it, metres.</summary>
    public const float Reach = 2.4f;

    private const float Speed = 5.5f, Radius = 0.4f, DoorWidth = 3.2f;
    private static readonly Vector3 CameraOffset = new(0, 12.5f, 9.9f);

    /// <summary>The building shown.</summary>
    public Venue Venue;

    /// <summary>True while a conversation is open: nothing moves.</summary>
    public bool Paused;

    private readonly List<Rect2> _solid = new();
    private Node3D _root, _hero;
    private Camera3D _camera;
    private AnimationPlayer _animation;

    /// <summary>Where the operative stands, metres from the room's centre.</summary>
    public Vector2 Position { get; private set; }

    private readonly JumpArc _air = new();

    /// <summary>How far off the floor the operative is, in metres.</summary>
    public float Height => _air.Height;

    /// <summary>Jumps, unless a conversation or save has paused the room.</summary>
    public void Jump()
    {
        if (!Paused)
            _air.Jump();
    }

    /// <summary>From the air, slams the floor. Nothing indoors can be hurt by it.</summary>
    public void GroundPound()
    {
        if (!Paused)
            _air.Pound();
    }

    /// <summary>Builds the viewport, room, scenery, spots and operative.</summary>
    public override void _Ready()
    {
        Name = "VenueInterior";
        Layer = 2;
        var screen = new SubViewportContainer { Stretch = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        screen.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(screen);
        var viewport = new SubViewport { OwnWorld3D = true, HandleInputLocally = false };
        screen.AddChild(viewport);
        _root = new Node3D();
        viewport.AddChild(_root);
        _root.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color("080a12"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("b8c0e0"),
                AmbientLightEnergy = 0.7f,
            },
        });
        _root.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-55, 25, 0), LightEnergy = 0.9f, ShadowEnabled = true });
        _camera = new Camera3D { Fov = 40, Current = true };
        _root.AddChild(_camera);
        BuildRoom();
        foreach (VenueProp prop in Venue.Props)
        {
            if (prop.Model.StartsWith("mini_characters/"))
                AddBystander(prop);
            else
                AddModel(prop);
        }
        BuildFeatures();
        // The platform edge: nobody walks on the lines.
        foreach (float z in Venue.Tracks)
            _solid.Add(new Rect2(-Venue.Room.X / 2, z - 1.6f, Venue.Room.X, 3.2f));
        foreach (VenueSpot spot in Venue.Spots)
            AddSpot(spot);
        _hero = new Node3D { Name = "Hero" };
        _root.AddChild(_hero);
        _animation = CharacterModel.Add(_hero, StreetHero.ModelOf(OperativeRoster.Current.Active));
        Position = Venue.Entry;
        // Faces into the room.
        _hero.Rotation = new Vector3(0, Mathf.Pi, 0);
        Follow();
    }

    /// <summary>Walks with the movement actions.</summary>
    public override void _Process(double delta)
    {
        _air.Tick((float)delta);
        Vector2 direction = Paused || _air.Rooted ? Vector2.Zero : Input.GetVector("world_left", "world_right", "world_up", "world_down");
        Walk(direction * Speed * (float)delta);
        float heading = direction != Vector2.Zero ? Mathf.Atan2(direction.X, direction.Y) : _hero.Rotation.Y;
        _hero.Rotation = new Vector3(_air.Bend(_animation), heading, 0);
        string wanted = _air.Pounding ? JumpArc.Clip(_animation, "pound-fall", "crouch")
            : _air.Recovering ? JumpArc.Clip(_animation, "pound-land", "crouch")
            : _air.Airborne ? "jump" : direction == Vector2.Zero ? "idle" : "walk";
        if (_animation.HasAnimation(wanted) && _animation.AssignedAnimation != wanted)
            _animation.Play(wanted);
    }

    /// <summary>Moves by a step, sliding along whatever is in the way.</summary>
    public void Walk(Vector2 step)
    {
        if (CanStand(Position + new Vector2(step.X, 0)))
            Position += new Vector2(step.X, 0);
        if (CanStand(Position + new Vector2(0, step.Y)))
            Position += new Vector2(0, step.Y);
        Follow();
    }

    /// <summary>Inside the walls and clear of every solid thing.</summary>
    public bool CanStand(Vector2 at) =>
        Mathf.Abs(at.X) <= Venue.Room.X / 2 - Radius && Mathf.Abs(at.Y) <= Venue.Room.Y / 2 - Radius
        && !_solid.Any(box => box.Grow(Radius).HasPoint(at));

    /// <summary>Puts the operative somewhere, for tests.</summary>
    public void PlaceAt(Vector2 at)
    {
        Position = at;
        Follow();
    }

    /// <summary>The closest spot within reach, the door counting as the way out; null when none.</summary>
    public VenueSpot Nearest()
    {
        var exit = new VenueSpot(SpotKind.Exit, "Leave building", "", new Vector2(0, Venue.Room.Y / 2));
        return Venue.Spots.Append(exit).Where(spot => spot.At.DistanceTo(Position) <= Reach)
            .MinBy(spot => spot.At.DistanceTo(Position));
    }

    /// <summary>Draws the operative and camera at the current position.</summary>
    private void Follow()
    {
        _hero.Position = new Vector3(Position.X, _air.Height, Position.Y);
        // The camera stays on the floor, so a jump shows as one.
        Vector3 floor = _hero.Position with { Y = 0 };
        _camera.Position = floor + CameraOffset;
        _camera.LookAt(floor + Vector3.Up, Vector3.Up);
    }

    /// <summary>The floor, three full walls, low front walls either side of the door, and the door frame.</summary>
    private void BuildRoom()
    {
        float halfX = Venue.Room.X / 2, halfZ = Venue.Room.Y / 2;
        AddBox(new Vector3(Venue.Room.X, 0.2f, Venue.Room.Y), new Vector3(0, -0.1f, 0), Matte(Venue.Floor));
        var wall = Matte(Venue.Wall);
        // Grounds have a waist-high fence; buildings have walls.
        float high = Venue.OpenAir ? 1.1f : 4f;
        AddBox(new Vector3(Venue.Room.X, high, 0.3f), new Vector3(0, high / 2, -halfZ - 0.15f), wall);
        AddBox(new Vector3(Venue.Room.X, 0.15f, 0.1f), new Vector3(0, high * 0.8f, -halfZ), NeonCity.Glow(Venue.Accent));
        Decorate(halfX, halfZ);
        foreach (float side in new[] { -1f, 1f })
        {
            SideWall(side * (halfX + 0.15f), halfZ, high, wall);
            // Low, so the camera sees over it.
            float width = halfX - DoorWidth / 2;
            AddBox(new Vector3(width, 0.6f, 0.3f), new Vector3(side * (DoorWidth / 2 + width / 2), 0.3f, halfZ + 0.15f), wall);
            AddBox(new Vector3(0.25f, 1.6f, 0.3f), new Vector3(side * DoorWidth / 2, 0.8f, halfZ + 0.15f), NeonCity.Glow(Venue.Accent));
        }
        AddBox(new Vector3(DoorWidth, 0.04f, 1.2f), new Vector3(0, 0.02f, halfZ - 0.6f), NeonCity.Glow(Venue.Accent.Darkened(0.4f)));
    }

    /// <summary>Floor tiles, pillars and what hangs on the back wall.</summary>
    private void Decorate(float halfX, float halfZ)
    {
        Floor(halfX, halfZ);
        if (!Venue.OpenAir)
            Trim(halfX, halfZ);
        bool station = Venue.Kind == VenueKind.TrainStation, museum = Venue.Kind == VenueKind.Museum;
        if (!Venue.OpenAir && Venue.Kind != VenueKind.Theater)
        {
            // Framed pictures, chalkboards, or tall windows.
            bool school = Venue.Kind == VenueKind.School;
            for (float x = -halfX + 4; x <= halfX - 4; x += museum ? 5 : school ? 9 : 6)
            {
                var at = new Vector3(x, museum || school ? 2f : 2.1f, -halfZ + 0.04f);
                if (museum || school)
                    AddBox(new Vector3(school ? 6.4f : 2.4f, school ? 2.4f : 1.8f, 0.05f), at, Matte(new Color(school ? "8a6a42" : "c9a25a")));
                if (school)
                {
                    AddBox(new Vector3(6, 2, 0.08f), at, Matte(new Color("1f4a38")));
                    AddBox(new Vector3(3.5f, 0.08f, 0.1f), at + new Vector3(-0.8f, 0.4f, 0), Matte(new Color("e8f0e8")));
                    continue;
                }
                Color inside = museum ? Color.FromHsv(Mathf.PosMod(x * 0.037f, 1f), 0.45f, 0.6f) : Venue.Accent.Darkened(0.55f);
                AddBox(new Vector3(museum ? 2f : 2.2f, museum ? 1.4f : 2.8f, 0.08f), at, NeonCity.Glow(inside));
            }
        }
        var pillar = Matte(Venue.Wall.Lightened(0.2f));
        float[] acrossAt = station ? new[] { -22f, -14f, 14f, 22f } : museum ? new[] { -9.5f, 9.5f }
            : Venue.Kind == VenueKind.Mall ? new[] { -15f, 15f } : System.Array.Empty<float>();
        foreach (float x in acrossAt)
        {
            foreach (float z in station ? new[] { 11f, -0.5f } : new[] { -5f, 5.5f })
            {
                AddBox(new Vector3(0.9f, 4.2f, 0.9f), new Vector3(x, 2.1f, z), pillar);
                AddBox(new Vector3(1.3f, 0.3f, 1.3f), new Vector3(x, 4.3f, z), NeonCity.Glow(Venue.Accent.Darkened(0.2f)));
                _solid.Add(new Rect2(x - 0.45f, z - 0.45f, 0.9f, 0.9f));
            }
        }
        if (museum)
        {
            AddBox(new Vector3(14, 0.03f, 10), new Vector3(0, 0.02f, 5), Matte(Venue.Accent.Darkened(0.45f)));
            AddBox(new Vector3(12.6f, 0.04f, 8.6f), new Vector3(0, 0.025f, 5), Matte(new Color("5a2f3a")));
        }
        if (Venue.OpenAir || Venue.Kind is VenueKind.Theater or VenueKind.Mall)
        {
            // The path, or aisle, up from the door.
            AddBox(new Vector3(4, 0.03f, Venue.Room.Y - 8), new Vector3(0, 0.02f, 4),
                Matte(Venue.Kind == VenueKind.Theater ? new Color("8a2c38") : Venue.Floor.Lightened(0.25f)));
        }
    }

    /// <summary>
    /// The floor's surface: boards in the school, theater and museum, checked tiles in the shops, carpet
    /// squares at the airport, paving on the quay and midway, mown stripes at the zoo.
    /// </summary>
    private void Floor(float halfX, float halfZ)
    {
        var light = Matte(Venue.Floor.Lightened(0.07f));
        var seam = Matte(Venue.Floor.Darkened(0.3f));
        void Flat(float x, float z, float width, float depth, Material material) =>
            AddBox(new Vector3(width, 0.02f, depth), new Vector3(x + width / 2, 0.005f, z + depth / 2), material);
        switch (Venue.Kind)
        {
            case VenueKind.School or VenueKind.Theater or VenueKind.Museum:
                int board = 0;
                for (float z = -halfZ; z < halfZ; z += 0.8f, board++)
                {
                    Flat(-halfX, z, Venue.Room.X, 0.05f, seam);
                    for (float x = -halfX + board * 1.9f % 6; x < halfX; x += 6)
                        Flat(x, z, 0.05f, 0.8f, seam);
                }
                break;
            case VenueKind.Zoo:
                for (float x = -halfX; x < halfX; x += 6)
                    Flat(x, -halfZ, Mathf.Min(3, halfX - x), Venue.Room.Y, light);
                break;
            case VenueKind.Seaport or VenueKind.ThemePark or VenueKind.TrainStation:
                for (float z = -halfZ; z < halfZ; z += 2)
                    Flat(-halfX, z, Venue.Room.X, 0.06f, seam);
                int row = 0;
                for (float z = -halfZ; z < halfZ; z += 2, row++)
                {
                    for (float x = -halfX + row % 2 * 2; x < halfX; x += 4)
                        Flat(x, z, 0.06f, Mathf.Min(2, halfZ - z), seam);
                }
                break;
            default:
                const float tile = 2f;
                for (int x = 0; x < Venue.Room.X / tile; x++)
                {
                    for (int z = 0; z < Venue.Room.Y / tile; z++)
                    {
                        if ((x + z) % 2 == 0)
                            Flat(-halfX + x * tile, -halfZ + z * tile, tile, tile, light);
                    }
                }
                break;
        }
    }

    /// <summary>Skirting and upright mouldings on the walls, and hanging lamps along the back.</summary>
    private void Trim(float halfX, float halfZ)
    {
        var dark = Matte(Venue.Wall.Darkened(0.35f));
        var pale = Matte(Venue.Wall.Lightened(0.18f));
        AddBox(new Vector3(Venue.Room.X, 0.7f, 0.08f), new Vector3(0, 0.35f, -halfZ + 0.01f), dark);
        AddBox(new Vector3(Venue.Room.X, 0.2f, 0.2f), new Vector3(0, 4f, -halfZ), pale);
        for (float x = -halfX + 1; x <= halfX - 1; x += 6)
            AddBox(new Vector3(0.3f, 4, 0.14f), new Vector3(x, 2, -halfZ + 0.02f), pale);
        foreach (float side in new[] { -halfX + 0.02f, halfX - 0.02f })
        {
            for (float z = -halfZ + 3; z <= halfZ - 2; z += 6)
            {
                if (!Venue.Tracks.Any(track => Mathf.Abs(z - track) < 2.2f))
                    AddBox(new Vector3(0.14f, 4, 0.3f), new Vector3(side, 2, z), pale);
            }
        }
        for (float x = -halfX + 4; x <= halfX - 4; x += 8)
        {
            AddBox(new Vector3(0.05f, 1.2f, 0.05f), new Vector3(x, 4.4f, -halfZ + 1.2f), dark);
            AddBox(new Vector3(0.9f, 0.18f, 0.9f), new Vector3(x, 3.75f, -halfZ + 1.2f), NeonCity.Glow(new Color("ffe9b8")));
        }
    }

    /// <summary>Water, paddocks, the stage, the fountain and the wheel, where the venue has them.</summary>
    private void BuildFeatures()
    {
        foreach (Rect2 water in Venue.Water)
        {
            var middle = water.GetCenter();
            AddBox(new Vector3(water.Size.X, 0.06f, water.Size.Y), new Vector3(middle.X, 0.04f, middle.Y), Matte(new Color("24657c")));
            _solid.Add(water);
        }
        var rail = Matte(new Color("8a6a42"));
        foreach (Rect2 pen in Venue.Pens)
        {
            var middle = pen.GetCenter();
            AddBox(new Vector3(pen.Size.X, 0.04f, pen.Size.Y), new Vector3(middle.X, 0.02f, middle.Y), Matte(new Color("b9a27e")));
            foreach (float z in new[] { pen.Position.Y, pen.End.Y })
                AddBox(new Vector3(pen.Size.X, 0.15f, 0.15f), new Vector3(middle.X, 0.9f, z), rail);
            foreach (float x in new[] { pen.Position.X, pen.End.X })
                AddBox(new Vector3(0.15f, 0.15f, pen.Size.Y), new Vector3(x, 0.9f, middle.Y), rail);
            for (float x = pen.Position.X; x <= pen.End.X; x += 2)
            {
                foreach (float z in new[] { pen.Position.Y, pen.End.Y })
                    AddBox(new Vector3(0.2f, 1.1f, 0.2f), new Vector3(x, 0.55f, z), rail);
            }
            _solid.Add(pen);
        }
        if (Venue.Stage.HasArea())
        {
            var middle = Venue.Stage.GetCenter();
            AddBox(new Vector3(Venue.Stage.Size.X, 1, Venue.Stage.Size.Y), new Vector3(middle.X, 0.5f, middle.Y), Matte(new Color("7a5a3a")));
            AddBox(new Vector3(Venue.Stage.Size.X, 0.12f, 0.12f), new Vector3(middle.X, 1f, Venue.Stage.End.Y), NeonCity.Glow(new Color("fff2c8")));
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < 4; i++)
                    AddBox(new Vector3(1.3f, 4, 0.7f), new Vector3(side * (13.5f - i * 1.4f), 2.6f, Venue.Stage.Position.Y + 0.6f + i % 2 * 0.3f), Matte(new Color(i % 2 == 0 ? "a8242f" : "87192a")));
            }
            _solid.Add(Venue.Stage);
        }
        if (Venue.Fountain is { } pool)
        {
            var at = new Vector3(pool.X, 0, pool.Y);
            foreach (var (radius, height, colour) in new[] { (2.4f, 0.6f, "d8d2c4"), (2.0f, 0.66f, "4fb8d8"), (0.4f, 2f, "d8d2c4"), (0.9f, 2.1f, "4fb8d8") })
                _root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height }, MaterialOverride = Matte(new Color(colour)), Position = at + Vector3.Up * height / 2 });
            _solid.Add(new Rect2(pool - Vector2.One * 1.9f, Vector2.One * 3.8f));
        }
        if (Venue.Wheel is { } wheel)
        {
            VenueFacade.Wheel(_root, new Vector3(wheel.X, 6, wheel.Y), 5);
            _solid.Add(new Rect2(wheel.X - 3.5f, wheel.Y - 1.5f, 7, 2));
        }
    }

    /// <summary>A lit board on two posts, listing the lines.</summary>
    private void DepartureBoard(Vector2 at)
    {
        var post = Matte(Venue.Wall.Lightened(0.3f));
        foreach (float side in new[] { -1.6f, 1.6f })
            AddBox(new Vector3(0.18f, 2.2f, 0.18f), new Vector3(at.X + side, 1.1f, at.Y), post);
        AddBox(new Vector3(3.8f, 1.6f, 0.2f), new Vector3(at.X, 2.4f, at.Y), Matte(new Color("05070c")));
        string[] lines = { "5ee07a", "ff6a5a", "8a8f9c" };
        for (int i = 0; i < lines.Length; i++)
            AddBox(new Vector3(3f, 0.18f, 0.05f), new Vector3(at.X, 2.85f - i * 0.45f, at.Y + 0.12f), NeonCity.Glow(new Color(lines[i])));
        _solid.Add(new Rect2(at.X - 1.7f, at.Y - 0.15f, 3.4f, 0.3f));
    }

    /// <summary>One side wall, open wherever a track passes through, with a lit frame round each opening.</summary>
    private void SideWall(float x, float halfZ, float high, Material wall)
    {
        const float opening = 1.9f;
        float from = -halfZ;
        foreach (float track in Venue.Tracks.Order())
        {
            float to = track - opening;
            if (to > from)
                AddBox(new Vector3(0.3f, high, to - from), new Vector3(x, high / 2, (from + to) / 2), wall);
            foreach (float post in new[] { track - opening, track + opening })
                AddBox(new Vector3(0.45f, 4, 0.25f), new Vector3(x, 2, post), NeonCity.Glow(Venue.Accent));
            AddBox(new Vector3(0.45f, 0.25f, opening * 2), new Vector3(x, 4, track), NeonCity.Glow(Venue.Accent));
            // The dark of the tunnel beneath the rails' continuation.
            AddBox(new Vector3(20, 0.2f, opening * 2), new Vector3(x + Mathf.Sign(x) * 10, -0.12f, track), Matte(new Color("05070c")));
            from = track + opening;
        }
        AddBox(new Vector3(0.3f, high, halfZ - from), new Vector3(x, high / 2, (from + halfZ) / 2), wall);
        if (Venue.Tracks.Count > 0)
        {
            // A painted line along the platform edge.
            float edge = Venue.Tracks.Max() + 2f;
            if (x > 0)
                AddBox(new Vector3(Venue.Room.X, 0.02f, 0.3f), new Vector3(0, 0.02f, edge), NeonCity.Glow(new Color("e8c34a")));
        }
    }

    /// <summary>Someone standing about, who cannot be spoken to.</summary>
    private void AddBystander(VenueProp prop)
    {
        var person = new Node3D { Position = new Vector3(prop.At.X, 0, prop.At.Y), RotationDegrees = new Vector3(0, prop.Degrees, 0) };
        _root.AddChild(person);
        CharacterModel.Add(person, prop.Model.GetFile()).Play("idle");
        person.Position += Vector3.Up * prop.Lift;
        _solid.Add(new Rect2(prop.At - Vector2.One * 0.3f, Vector2.One * 0.6f));
    }

    /// <summary>A person or exhibit with its name above it; a hidden item is only a small glint.</summary>
    private void AddSpot(VenueSpot spot)
    {
        var at = new Vector3(spot.At.X, 0, spot.At.Y);
        if (spot.Kind == SpotKind.Find)
        {
            AddBox(new Vector3(0.22f, 0.22f, 0.22f), at + Vector3.Up * 0.3f, NeonCity.Glow(new Color("fff2a8")));
            return;
        }
        if (spot.Kind == SpotKind.Person)
        {
            var person = new Node3D { Position = at };
            _root.AddChild(person);
            CharacterModel.Add(person, spot.Model.GetFile()).Play("idle");
            _solid.Add(new Rect2(spot.At - Vector2.One * 0.3f, Vector2.One * 0.6f));
        }
        else if (spot.Model == "board")
        {
            DepartureBoard(spot.At + spot.Offset);
        }
        else if (spot.Model.StartsWith(VenuePieces.Prefix))
        {
            // Small pieces go on a plinth, so they can be seen.
            bool raised = spot.Model == VenuePieces.Prefix + "drone";
            if (raised)
                AddBox(new Vector3(1.6f, 0.6f, 1.6f), at + Vector3.Up * 0.3f, Matte(Venue.Wall.Lightened(0.15f)));
            Vector3 stands = at + new Vector3(spot.Offset.X, raised ? 0.6f : 0, spot.Offset.Y);
            _solid.Add(VenuePieces.Build(_root, spot.Model, stands, spot.Degrees));
        }
        else if (spot.Model.Length > 0)
        {
            // A model on a plinth.
            AddBox(new Vector3(1.6f, 0.6f, 1.6f), at + Vector3.Up * 0.3f, Matte(Venue.Wall.Lightened(0.15f)));
            var stand = new Node3D { Position = at + Vector3.Up * 0.6f };
            _root.AddChild(stand);
            CharacterModel.Add(stand, spot.Model.GetFile()).Play("idle");
            _solid.Add(new Rect2(spot.At - Vector2.One * 0.8f, Vector2.One * 1.6f));
        }
        _root.AddChild(new Label3D
        {
            Text = WorldText.GetText(spot.Name),
            Font = GD.Load<Font>("res://assets/fonts/NotoSans-Regular.ttf"),
            Modulate = spot.Kind == SpotKind.Person ? new Color("a0e080") : Venue.Accent,
            OutlineSize = 16,
            FontSize = 56,
            PixelSize = 0.0055f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Position = at + Vector3.Up * 2.8f,
        });
    }

    /// <summary>Stands a prop on the floor, and blocks its footprint if it is solid.</summary>
    private void AddModel(VenueProp prop)
    {
        var at = new Vector3(prop.At.X, prop.Lift, prop.At.Y);
        Rect2 footprint;
        if (prop.Model.StartsWith(VenuePieces.Prefix))
            footprint = VenuePieces.Build(_root, prop.Model, at, prop.Degrees, prop.Scale);
        else
            VenueModels.Add(_root, prop.Model, at, prop.Scale, prop.Degrees, prop.Fit, out footprint);
        if (prop.Solid)
            _solid.Add(footprint);
    }

    /// <summary>A plain box in the room.</summary>
    private void AddBox(Vector3 size, Vector3 position, Material material) =>
        _root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = material, Position = position });

    /// <summary>A plain material in one colour.</summary>
    private static StandardMaterial3D Matte(Color colour) => new() { AlbedoColor = colour };
}
