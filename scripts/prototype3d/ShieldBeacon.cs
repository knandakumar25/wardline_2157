using Godot;

namespace Wardline;

/// <summary>The demolition beacon: parried shots knock down its shield, then the sword destroys it.</summary>
public partial class ShieldBeacon : StaticBody3D, IStrikeable
{
    /// <summary>Parries needed to overload the shield.</summary>
    public const int ShieldCharges = 2;

    /// <summary>Parried shots only count this close to the beacon, in metres.</summary>
    public const float ParryRange = 20;

    /// <summary>Shield charges left.</summary>
    public int Charges { get; private set; } = ShieldCharges;

    /// <summary>True while the shield is up.</summary>
    public bool Shielded => Charges > 0;

    private float _integrity = 100;

    /// <inheritdoc/>
    public bool Alive => _integrity > 0;

    /// <summary>Raised when destroyed.</summary>
    public event System.Action Neutralized;

    private MeshInstance3D _shield;
    private StandardMaterial3D _core;

    /// <summary>A glowing pylon inside a translucent shield.</summary>
    public override void _Ready()
    {
        AddToGroup(IStrikeable.Group);
        AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.8f, Height = 3 }, Position = new Vector3(0, 1.5f, 0) });
        _core = NeonCity.Glow(new Color(1.0f, 0.35f, 0.15f));
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.8f, Height = 3 }, MaterialOverride = _core, Position = new Vector3(0, 1.5f, 0) });
        var glass = NeonCity.Glow(new Color(0.3f, 0.8f, 1.0f, 0.3f));
        glass.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        _shield = new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.9f, Height = 3.8f }, MaterialOverride = glass, Position = new Vector3(0, 1.5f, 0) };
        AddChild(_shield);
    }

    /// <summary>Knocks down one shield charge; true when that was the last.</summary>
    public bool HitShield()
    {
        if (!Shielded)
            return false;
        Charges--;
        _shield.Visible = Shielded;
        return !Shielded;
    }

    /// <inheritdoc/>
    public void TakeHit(float damage)
    {
        if (Shielded || !Alive)
            return;
        _integrity -= damage;
        if (Alive)
            return;
        _core.AlbedoColor = _core.Emission = new Color(0.15f, 0.15f, 0.2f);
        NeonCity.PlayOnce(GetParent(), StandInAssets.Explosion, -6);
        Neutralized?.Invoke();
    }
}
