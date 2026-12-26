using Godot;

namespace Wardline;

/// <summary>A standing target that takes three hits, falls, and gets up again. It does not fight back.</summary>
public partial class PracticeRobot : StaticBody3D, IStrikeable
{
    /// <summary>Hits needed to knock it down.</summary>
    public const int MaxHealth = 3;

    private const float DownSeconds = 2.5f;

    /// <summary>Hits left.</summary>
    public int Health { get; private set; } = MaxHealth;

    /// <summary>False while it is lying down.</summary>
    public bool Alive => Health > 0;

    private AnimationPlayer _animation;
    private Label3D _label;
    private float _down;

    /// <summary>Loads the robot, its collider and its health text.</summary>
    public override void _Ready()
    {
        AddToGroup(IStrikeable.Group);
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.45f, Height = 1.8f }, Position = new Vector3(0, 0.9f, 0) });
        var body = new Node3D { RotationDegrees = new Vector3(0, -90, 0) };
        AddChild(body);
        _animation = CharacterModel.Add(body, "character-robot");
        _label = new Label3D { Position = new Vector3(0, 2.4f, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 64, PixelSize = 0.006f };
        AddChild(_label);
        Recover();
    }

    /// <summary>Takes one hit; the last one knocks it down.</summary>
    public void TakeHit(float damage = 0)
    {
        if (!Alive)
            return;
        Health--;
        _label.Text = Alive ? $"{Health} / {MaxHealth}" : "Down";
        if (Alive)
        {
            _animation.Stop();
            _animation.Play("emote-no", -1, 2.0f);
        }
        else
        {
            _down = DownSeconds;
            _animation.Play("die");
        }
    }

    /// <summary>Returns to idle after a flinch and gets up again after a fall.</summary>
    public override void _Process(double delta)
    {
        if (!Alive)
        {
            _down -= (float)delta;
            if (_down <= 0)
                Recover();
        }
        else if (!_animation.IsPlaying())
            _animation.Play("idle");
    }

    /// <summary>Full health, standing.</summary>
    private void Recover()
    {
        Health = MaxHealth;
        _label.Text = $"{Health} / {MaxHealth}";
        _animation.Play("idle");
    }
}
