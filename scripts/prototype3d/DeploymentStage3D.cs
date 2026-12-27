using Godot;

namespace Wardline;

/// <summary>
/// The 3D picture for the deployment film. Like the 2D stage it replaces, everything is a function of the
/// film's clock: the occupied city, Kaito, his run across the city and the AXIOM-7 transmission.
/// </summary>
public partial class DeploymentStage3D : SubViewportContainer
{
    private Node3D _world, _hero, _drones, _signal;
    private Camera3D _camera;
    private AnimationPlayer _animation;
    private double _seconds;

    /// <summary>The shot on screen, 0 to 3, matching the film's shot labels.</summary>
    public int Shot { get; private set; }

    /// <summary>The shot at a time.</summary>
    public static int ShotAt(double time) => time < 10 ? 0 : time < 20 ? 1 : time < 32 ? 2 : 3;

    /// <summary>Builds the street, the hero, the patrol drones and the transmission core.</summary>
    public override void _Ready()
    {
        Name = "Stage3D";
        Stretch = true;
        MouseFilter = MouseFilterEnum.Ignore;
        var viewport = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X };
        AddChild(viewport);
        _world = new Node3D();
        viewport.AddChild(_world);
        NeonCity.Night(_world);
        Cutscene3D.BuildSet(_world, "street");

        _hero = new Node3D();
        _world.AddChild(_hero);
        _animation = CharacterModel.Add(_hero, StreetHero.ModelOf("Cyber Shogun"));

        _drones = new Node3D();
        _world.AddChild(_drones);
        for (int i = 0; i < 3; i++)
        {
            var drone = new Node3D { Position = new Vector3((i - 1) * 4, 2.6f + i % 2, -2) };
            _drones.AddChild(drone);
            CharacterModel.Add(drone, "character-robot").Play("idle");
            NeonCity.Strip(drone, new Vector3(0, -0.2f, 0), new Vector3(1.2f, 0.08f, 0.08f), new Color(1.0f, 0.2f, 0.25f));
        }

        _signal = new Node3D { Position = new Vector3(0, 2.2f, 0) };
        _world.AddChild(_signal);
        var cyan = new Color(0.23f, 0.82f, 0.91f);
        _signal.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.6f, Height = 1.2f }, MaterialOverride = NeonCity.Glow(cyan) });
        for (int i = 0; i < 3; i++)
            _signal.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 1.0f + i * 0.5f, OuterRadius = 1.06f + i * 0.5f }, MaterialOverride = NeonCity.Glow(cyan), RotationDegrees = new Vector3(90, 0, 0) });
        NeonCity.Sign(_signal, new Vector3(0, 2.6f, 0), "AXIOM-7", cyan);

        _camera = new Camera3D { Fov = 40, Current = true };
        _world.AddChild(_camera);
        Sample(_seconds);
    }

    /// <summary>Sets every object and the camera to their state at a time.</summary>
    public void Sample(double time)
    {
        _seconds = time;
        Shot = ShotAt(time);
        if (_camera == null)
            return;
        float t = (float)time;
        _drones.Visible = Shot is 0 or 2;
        _signal.Visible = Shot == 3;
        _hero.Visible = Shot is 1 or 2;
        for (int i = 0; i < _drones.GetChildCount(); i++)
        {
            var drone = _drones.GetChild<Node3D>(i);
            drone.Position = new Vector3((i - 1) * 4 + Mathf.Sin(t * 0.5f + i * 2) * 2, 2.6f + i % 2 + Mathf.Sin(t * 2 + i) * 0.15f, -2);
        }

        // Kaito waits in the second shot and runs east in the third.
        float run = Shot == 2 ? (t - 20) * 1.4f - 8 : 0;
        _hero.Position = new Vector3(run, 0, 0);
        _hero.Rotation = new Vector3(0, Shot == 2 ? Mathf.Pi / 2 : 0, 0);
        string pose = Shot == 2 ? "sprint" : "idle";
        if (_animation.CurrentAnimation != pose)
            _animation.Play(pose);

        (Vector3 from, Vector3 to) = Shot switch
        {
            0 => (new Vector3(-6 + t * 0.9f, 7.5f, 16 - t * 0.3f), new Vector3(0, 1.5f, -4)),
            1 => (new Vector3(1.8f - (t - 10) * 0.12f, 1.8f, 5.5f - (t - 10) * 0.15f), new Vector3(0, 0.9f, 0)),
            2 => (new Vector3(run - 3, 4, 9), new Vector3(run + 1.5f, 0.8f, 0)),
            _ => (new Vector3(0, 2.6f, 9 - (t - 32) * 0.2f), new Vector3(0, 2.4f, 0)),
        };
        _camera.Position = from;
        _camera.LookAt(to, Vector3.Up);
        _signal.Scale = Vector3.One * (1 + Mathf.Sin(t * 3) * 0.03f);
    }
}
