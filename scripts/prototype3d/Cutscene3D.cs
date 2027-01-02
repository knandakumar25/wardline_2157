using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// The 3D picture for a story cutscene. It replaces the painted stage of an existing cutscene overlay and
/// leaves that overlay's timeline, voice, subtitles and skip button in charge. It builds a small set for the
/// scene, stands its cast in it and reads the current subtitle: a named speaker gets a close shot and gestures,
/// and narration or silence gets a wide shot.
/// </summary>
public partial class Cutscene3D : SubViewportContainer
{
    /// <summary>What a scene looks like: its set, who stands in it, and whether a boss stands or lies behind.</summary>
    private sealed record Look(string Set, string[] Cast, string Villain = null, bool Fallen = false);

    private const string K = "KAITO", O = "OCEANUS", T = "TITAN", A = "AURA", M = "MIRAGE", S = "SURYA";
    private static readonly string[] All = { K, O, T, A, M, S }, Five = { K, O, T, A, M };

    private static readonly Dictionary<string, Look> Looks = new()
    {
        ["TokyoRemembers"] = new("dojo", new[] { K }),
        ["ConcreteWildfireIntro"] = new("fire", new[] { K }),
        ["WildfireAftermath"] = new("fire", new[] { K, O, T }),
        ["NeonRustIntro"] = new("industry", new[] { K, O, T }),
        ["NeonRustAftermath"] = new("industry", Five),
        ["ShatteredAegisIntro"] = new("fortress", All, "VOSS"),
        ["ActIIOpening"] = new("street", All),
        ["NamesWithoutNumbersAftermath"] = new("registry", new[] { K, O, T, A, M, "CIVILIAN AMARA" }),
        ["CyberGraveIntro"] = new("lab", All),
        ["CyberGraveAftermath"] = new("lab", Five),
        ["FoundryForgeIntro"] = new("foundry", Five, "BOSS"),
        ["FoundryForgeAftermath"] = new("foundry", Five, "BOSS", true),
        ["StratosDocksIntro"] = new("docks", All, "BOSS"),
        ["StratosDocksAftermath"] = new("docks", All, "BOSS", true),
        ["SpireOuterHullIntro"] = new("summit", All, "BOSS"),
        ["SpireOuterHullAftermath"] = new("summit", All, "BOSS", true),
        ["CyberNexusIntro"] = new("nexus", All, "BOSS"),
        ["CyberNexusAftermath"] = new("nexus", All, "BOSS", true),
        ["ApexBastionIntro"] = new("fortress", All, "BOSS"),
        ["ApexBastionAftermath"] = new("fortress", All, "BOSS", true),
        ["JudgmentDayIntro"] = new("void", All, "VOID COMMANDER"),
        ["JudgmentDayAftermath"] = new("void", All, "VOID COMMANDER", true),
        ["ActIIEndScreen"] = new("docks", All),
        ["ActIIIStartScreen"] = new("summit", All),
        ["CampaignCredits"] = new("street", All),
        ["MainMenu"] = new("street", new[] { K }),
        ["GameHome"] = new("summit", new[] { K }),
        ["LevelSelection"] = new("nexus", Array.Empty<string>()),
        ["CharacterSelection"] = new("dojo", Array.Empty<string>()),
        ["OperativeUpgradeScreen"] = new("lab", Array.Empty<string>()),
        ["StoryIntro"] = new("registry", Array.Empty<string>()),
        ["LoadingScreen"] = new("industry", Array.Empty<string>()),
    };

    private readonly Dictionary<string, (Node3D Node, AnimationPlayer Animation, Vector3 Home)> _cast = new();
    private Node3D _world;
    private Camera3D _camera;
    private Label _subtitle;
    private string _line;
    private float _shot;
    private Look _look;

    /// <summary>Whose close shot is on screen; empty for a wide shot.</summary>
    public string Speaker { get; private set; } = "";

    /// <summary>
    /// Puts a 3D picture into a cutscene overlay that is already in the scene. Returns null, leaving the
    /// painted picture, for an overlay it does not know.
    /// </summary>
    public static Cutscene3D Dress(CanvasLayer overlay)
    {
        if (!Looks.TryGetValue(overlay.GetType().Name, out Look look))
            return null;
        var view = new Cutscene3D { Name = "Stage3D", _look = look, Stretch = true, MouseFilter = MouseFilterEnum.Ignore };
        overlay.AddChild(view);
        if (overlay.GetNodeOrNull<CanvasItem>("Stage") is { } painted)
        {
            painted.Visible = false;
            overlay.MoveChild(view, painted.GetIndex() + 1);
        }
        else
            overlay.MoveChild(view, 0);
        view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        view._subtitle = overlay.FindChild("Subtitle", true, false) as Label;
        return view;
    }

    /// <summary>
    /// Puts a 3D picture behind a text screen: just above its painted background, under a veil that keeps the
    /// text readable. The camera only holds the wide shot, as there are no subtitles.
    /// </summary>
    public static Cutscene3D Backdrop(Node screen, Control background, float dim = 0.62f)
    {
        if (background == null || !Looks.TryGetValue(screen.GetType().Name, out Look look))
            return null;
        var view = new Cutscene3D { Name = "Stage3D", _look = look, Stretch = true, MouseFilter = MouseFilterEnum.Ignore };
        background.AddChild(view);
        view.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var veil = new ColorRect { Name = "Veil", Color = new Color(0.01f, 0.02f, 0.05f, dim), MouseFilter = MouseFilterEnum.Ignore };
        background.AddChild(veil);
        veil.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        return view;
    }

    /// <summary>Builds the set, the cast and the camera in a world of their own.</summary>
    public override void _Ready()
    {
        var viewport = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X };
        AddChild(viewport);
        _world = new Node3D();
        viewport.AddChild(_world);
        NeonCity.Night(_world);
        BuildSet(_world, _look.Set);
        for (int i = 0; i < _look.Cast.Length; i++)
        {
            float x = (i - (_look.Cast.Length - 1) / 2f) * 1.5f;
            Stand(_look.Cast[i], new Vector3(x, 0, Mathf.Abs(x) * 0.18f), 1);
        }
        if (_look.Villain != null)
            Stand(_look.Villain, new Vector3(_look.Fallen ? 2.5f : 3.5f, _look.Fallen ? 0.5f : 0, -3.5f), 2.4f);
        _camera = new Camera3D { Fov = 40, Current = true };
        _world.AddChild(_camera);
        Frame(0);
    }

    /// <summary>Cuts when the subtitle changes, then drifts.</summary>
    public override void _Process(double delta)
    {
        string line = _subtitle?.Text ?? "";
        if (line != _line)
            Cut(line);
        _shot += (float)delta;
        Frame(_shot);
    }

    /// <summary>Starts the shot for a subtitle line, taking the speaker from the name before the colon.</summary>
    private void Cut(string line)
    {
        _line = line;
        _shot = 0;
        if (Speaker != "" && _cast.TryGetValue(Speaker, out var last))
        {
            last.Node.Position = last.Home;
            Pose(Speaker, "idle");
        }
        int colon = line.IndexOf(':');
        string name = colon > 0 ? line[..colon].Trim().ToUpperInvariant() : "";
        Speaker = _cast.ContainsKey(name) && !(_look.Fallen && name == _look.Villain) ? name : "";
        if (Speaker == "")
            return;
        var actor = _cast[Speaker];
        actor.Node.Position = actor.Home + new Vector3(0, 0, 0.7f);
        Pose(Speaker, "emote-yes");
        actor.Animation.Queue("idle");
    }

    /// <summary>Places the camera: close on the speaker, or slowly circling the whole set.</summary>
    private void Frame(float time)
    {
        if (Speaker != "")
        {
            Node3D actor = _cast[Speaker].Node;
            float size = actor.Scale.X;
            Vector3 face = actor.Position + Vector3.Up * 1.05f * size;
            _camera.Position = face + new Vector3(1.1f - time * 0.06f, 0.6f, 5.8f - Mathf.Min(time, 8) * 0.1f) * size;
            _camera.LookAt(face + Vector3.Down * 0.55f * size, Vector3.Up);
            return;
        }
        float sweep = Mathf.Sin(time * 0.12f) * 5;
        _camera.Position = new Vector3(sweep, 3.8f, 11 - Mathf.Min(time, 10) * 0.15f);
        _camera.LookAt(new Vector3(0, 0.6f, -1), Vector3.Up);
    }

    /// <summary>Stands one character, or a boss, in the set.</summary>
    private void Stand(string name, Vector3 position, float size)
    {
        var node = new Node3D { Position = position, Scale = Vector3.One * size };
        _world.AddChild(node);
        string model = name switch
        {
            K => CharacterModel.Kaito, O => "character-female-b", T => "character-male-d", A => "character-female-d",
            M => "character-male-e", S => "character-male-f", "CIVILIAN AMARA" => "character-female-c",
            "VOID COMMANDER" => "character-alien", _ => "character-robot",
        };
        AnimationPlayer animation = CharacterModel.Add(node, model);
        _cast[name] = (node, animation, position);
        if (_look.Fallen && name == _look.Villain)
        {
            node.RotationDegrees = new Vector3(-90, 35, 0);
            animation.Play("die");
            animation.Seek(animation.CurrentAnimationLength, true);
        }
        else
            animation.Play("idle");
    }

    /// <summary>Plays one of a character's animations.</summary>
    private void Pose(string name, string animation) => _cast[name].Animation.Play(animation, 0.2f);

    /// <summary>The ground and the props that tell the places apart.</summary>
    public static void BuildSet(Node3D world, string set)
    {
        (Color ground, Color accent) = set switch
        {
            "dojo" => (new Color(0.12f, 0.08f, 0.1f), new Color(1.0f, 0.75f, 0.25f)),
            "fire" => (new Color(0.13f, 0.07f, 0.06f), new Color(1.0f, 0.4f, 0.1f)),
            "industry" => (new Color(0.11f, 0.09f, 0.08f), new Color(1.0f, 0.6f, 0.2f)),
            "fortress" => (new Color(0.09f, 0.09f, 0.11f), new Color(1.0f, 0.2f, 0.25f)),
            "registry" => (new Color(0.08f, 0.1f, 0.13f), new Color(0.3f, 0.85f, 1.0f)),
            "lab" => (new Color(0.06f, 0.11f, 0.1f), new Color(0.3f, 1.0f, 0.6f)),
            "foundry" => (new Color(0.12f, 0.07f, 0.05f), new Color(1.0f, 0.35f, 0.05f)),
            "docks" => (new Color(0.08f, 0.11f, 0.15f), new Color(0.4f, 0.8f, 1.0f)),
            "summit" => (new Color(0.12f, 0.14f, 0.18f), new Color(0.75f, 0.85f, 1.0f)),
            "nexus" => (new Color(0.05f, 0.08f, 0.13f), new Color(0.1f, 0.95f, 1.0f)),
            "void" => (new Color(0.07f, 0.03f, 0.11f), new Color(0.75f, 0.3f, 1.0f)),
            _ => (new Color(0.08f, 0.08f, 0.12f), new Color(1.0f, 0.35f, 0.8f)),
        };
        world.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(60, 40) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = ground, Roughness = 0.7f } });
        foreach (float z in new[] { 2.6f, -4.6f })
            NeonCity.Strip(world, new Vector3(0, 0.02f, z), new Vector3(30, 0.04f, 0.1f), accent);
        world.AddChild(new OmniLight3D { Position = new Vector3(-3, 3, 3), LightColor = accent, LightEnergy = 1.2f, OmniRange = 14 });
        world.AddChild(new OmniLight3D { Position = new Vector3(2, 4, 4), LightColor = Colors.White, LightEnergy = 0.8f, OmniRange = 14 });

        // Grass, bushes and trees at the edges wherever the story is outdoors on Earth.
        if (set is "street" or "registry" or "dojo" or "industry" or "docks" or "summit" or "fortress")
        {
            var plants = new List<(string, Transform3D)>();
            string tree = set == "dojo" ? "tree_detailed" : set == "summit" ? "tree_pineTallA" : set == "docks" ? "tree_palmTall" : "tree_default";
            foreach (float x in new[] { -10.5f, -7.0f, 7.5f, 11.0f })
                plants.Add((tree, Nature.At(new Vector3(x, 0, -5.8f), 3, x)));
            for (int i = 0; i < 26; i++)
                plants.Add((new[] { "grass_large", "plant_bush", "grass_leafs" }[i % 3], Nature.At(new Vector3(i - 13, 0, -5.2f - i * 7 % 3 * 0.3f), 1.8f, i)));
            Nature.Scatter(world, plants);
        }
        if (set == "docks")
            world.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(60, 9) }, MaterialOverride = Nature.Water(), Position = new Vector3(0, 0.02f, -15.5f) });
        if (set is "industry" or "registry")
        {
            CpuParticles3D rain = Nature.Rain();
            rain.Position = new Vector3(0, 12, 0);
            rain.Emitting = true;
            rain.Preprocess = 1;
            world.AddChild(rain);
        }

        // A back line of large shapes, then smaller things in front of it.
        string[] back = set switch
        {
            "industry" or "foundry" => new[] { "city_industrial/detail-tank-large", "city_industrial/chimney-large", "city_industrial/water-tower" },
            "docks" => new[] { "city_industrial/shipping-container-a", "city_industrial/shipping-container-b" },
            "lab" or "nexus" => new[] { "space_kit/machine_generator" },
            "summit" or "void" => new[] { "space_kit/satelliteDish_large" },
            "fortress" => new[] { "city_industrial/shipping-container-b" },
            _ => new[] { "city_commercial/building-a", "city_commercial/building-c", "city_commercial/building-skyscraper-a", "city_commercial/building-e" },
        };
        float scale = set is "lab" or "nexus" or "summit" or "void" ? 3.5f : set is "docks" or "fortress" ? 5 : 4.5f;
        for (int i = 0; i < 7; i++)
            NeonCity.Place(world, back[i % back.Length], new Vector3((i - 3) * 5.2f, 0, -9 - i % 2 * 1.5f)).Scale = Vector3.One * scale;
        string front = set switch
        {
            "fire" or "fortress" => "city_roads/construction-barrier",
            "industry" or "foundry" or "docks" => "space_kit/barrels",
            "lab" or "nexus" => "space_kit/machine_generator",
            "summit" or "void" => "space_kit/barrels",
            "registry" => "city_roads/construction-fence",
            _ => "city_roads/light-curved",
        };
        foreach (float x in new[] { -8.0f, -5.5f, 6.0f, 8.5f })
            NeonCity.Place(world, front, new Vector3(x, 0, -4), x * 9).Scale = Vector3.One * 1.8f;

        // Flames, pods or pillars of light, and a turning core for the last fight.
        if (set is "fire" or "foundry")
            foreach (float x in new[] { -6.0f, -2.5f, 3.0f, 7.0f })
                world.AddChild(new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(0.9f, 1.8f, 0.9f) }, MaterialOverride = NeonCity.Glow(accent), Position = new Vector3(x, 0.9f, -5.2f) });
        if (set is "lab" or "nexus" or "registry")
            foreach (float x in new[] { -5.0f, -2.0f, 2.0f, 5.0f })
                world.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.45f, Height = 3 }, MaterialOverride = NeonCity.Glow(accent.Darkened(0.35f)), Position = new Vector3(x, 1.5f, -6) });
        if (set == "void")
            world.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.6f, Height = 3.2f }, MaterialOverride = NeonCity.Glow(accent), Position = new Vector3(-1, 4.5f, -8) });
    }
}
