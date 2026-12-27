using Godot;

namespace Wardline;

/// <summary>
/// Selection-screen animation preview for all six operatives; never writes campaign state. It shows the
/// operative's 3D model, as used in play, and performs the chosen action on a small lit stage. The class
/// keeps its historical name because the selection scene and tests refer to it.
/// </summary>
public partial class ShogunArtPreview : Control
{
    /// <summary>Stable registry ID of the operative currently shown.</summary>
    public string ActiveOperativeId { get; private set; } = "cyber_shogun";
    /// <summary>True when a model is on the stage.</summary>
    public bool HasArt => _animation != null;
    private int _abilityIndex = -1;
    /// <summary>Selected loadout slot, or -1 for ordinary movement and idle.</summary>
    public int CurrentAbilitySlot => _abilityIndex;
    /// <summary>Action currently being auditioned, independent of campaign state.</summary>
    public string CurrentAction { get; private set; } = "Idle";
    private string _name = "Cyber Shogun";
    private float _elapsed;
    private Node3D _actor, _model;
    private AnimationPlayer _animation;
    private MeshInstance3D _ring;

    /// <summary>Builds the stage: a viewport with its own world, a camera, lights, a floor and the effect ring.</summary>
    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        var screen = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Ignore };
        AddChild(screen);
        screen.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var viewport = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X };
        screen.AddChild(viewport);
        var world = new Node3D();
        viewport.AddChild(world);
        NeonCity.Night(world);
        world.AddChild(new OmniLight3D { Position = new Vector3(1, 2, 3), LightEnergy = 1.2f, OmniRange = 10 });
        NeonCity.Strip(world, new Vector3(0, -0.02f, 0), new Vector3(20, 0.03f, 0.06f), new Color(0.1f, 0.4f, 0.5f));
        var camera = new Camera3D { Fov = 40, Position = new Vector3(0, 1.0f, 4.2f), Current = true };
        world.AddChild(camera);
        _actor = new Node3D();
        world.AddChild(_actor);
        _ring = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.6f, OuterRadius = 0.68f }, MaterialOverride = NeonCity.Glow(new Color(0.25f, 0.9f, 1f)), Visible = false };
        _actor.AddChild(_ring);
        BuildModel();
    }

    /// <summary>Swaps in the current operative's model.</summary>
    private void BuildModel()
    {
        _model?.QueueFree();
        _model = new Node3D();
        _actor.AddChild(_model);
        _animation = CharacterModel.Add(_model, StreetHero.ModelOf(_name));
        Pose("idle");
    }

    /// <summary>Restarts the chosen preview action from its beginning.</summary>
    public void Preview(string action)
    {
        CurrentAction = action;
        _abilityIndex = -1;
        _elapsed = 0;
        _animation?.Stop();
    }

    /// <summary>Changes the preview body and resets motion without changing global selection or saves.</summary>
    public void SetOperative(string name)
    {
        string id = OperativeRegistry.GetProfile(name).Id;
        if (id != ActiveOperativeId)
        {
            ActiveOperativeId = id;
            _name = name;
            if (_actor != null)
                BuildModel();
        }
        Preview("Idle");
    }

    /// <summary>Routes a named loadout ability to its primary/secondary/dash/slam pose slot.</summary>
    public void PreviewAbility(string name, int index)
    {
        if (index < 0 || index > 3) return;
        Preview(name);
        _abilityIndex = index;
    }

    /// <summary>
    /// Advances visible previews and returns one-shot actions to idle. Abilities are shown by their slot:
    /// a strike, a guard ring, a dash across the stage and a leaping slam with its shockwave.
    /// </summary>
    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || _actor == null) return;
        _elapsed += (float)delta;
        if (_elapsed > 1.6f && CurrentAction is not ("Idle" or "Walk" or "Run"))
            Preview("Idle");
        float t = Mathf.Clamp(_elapsed / 1.2f, 0, 1);
        float lift = 0, offset = 0, ring = 0;
        string pose = CurrentAction switch
        {
            "Walk" => "walk",
            "Run" => "sprint",
            "Jump" or "Double jump" => "jump",
            "Katana" => "attack-melee-right",
            "Martial strike" => "attack-kick-right",
            _ => "idle",
        };
        if (CurrentAction is "Jump" or "Double jump")
            lift = Mathf.Sin(t * Mathf.Pi) * 0.7f + (CurrentAction == "Double jump" ? Mathf.Abs(Mathf.Sin(t * Mathf.Tau)) * 0.25f : 0);
        switch (_abilityIndex)
        {
            case 0:
                pose = "attack-melee-right";
                break;
            case 1:
                pose = "holding-both";
                ring = 1;
                break;
            case 2:
                pose = "sprint";
                offset = (Mathf.Clamp(_elapsed * 2, 0, 1) - 0.5f) * 2.4f;
                break;
            case 3:
                pose = _elapsed < 0.6f ? "jump" : "attack-kick-right";
                lift = _elapsed < 0.6f ? Mathf.Sin(_elapsed / 0.6f * Mathf.Pi) * 0.7f : 0;
                ring = _elapsed < 0.6f ? 0 : 0.4f + (_elapsed - 0.6f) * 2;
                break;
        }
        _actor.Position = new Vector3(offset, lift, 0);
        // Turned a little so strikes and strides can be seen.
        _model.Rotation = new Vector3(0, _abilityIndex == 2 || CurrentAction is "Walk" or "Run" ? Mathf.Pi / 2.6f : 0.35f, 0);
        _ring.Visible = ring > 0;
        _ring.Scale = Vector3.One * Mathf.Max(0.01f, ring);
        _ring.Position = new Vector3(0, _abilityIndex == 1 ? 0.7f : 0.05f, 0);
        _ring.RotationDegrees = new Vector3(_abilityIndex == 1 ? 90 : 0, 0, 0);
        Pose(pose);
    }

    /// <summary>Plays an animation when the model has it and is not already in it.</summary>
    private void Pose(string animation)
    {
        if (_animation.HasAnimation(animation) && _animation.CurrentAnimation != animation)
            _animation.Play(animation);
    }
}
