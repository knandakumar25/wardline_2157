using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>
/// A city operation in 3D: sentries and hazards along one street, a beacon that holds a gate shut, and the exit
/// behind it. It uses whichever squad member is active and never touches campaign progress. One metre is 80 of
/// the 2D pixels.
/// </summary>
public partial class OperationStreet : Mission3D
{
    /// <inheritdoc/>
    protected override bool Planted => !OperationId.StartsWith("mothership");

    private const float Pixel = 1 / 80f;

    /// <summary>Which operation; set by the scene.</summary>
    [Export] public string OperationId { get; set; } = "";

    /// <summary>The operation's layout and text.</summary>
    public StreetOperation Spec => _spec ??= StreetOperations.All[OperationId];

    /// <summary>The beacon to destroy.</summary>
    public ShieldBeacon Beacon { get; private set; }

    /// <summary>True once the beacon is destroyed and the gate is open.</summary>
    public bool BeaconDestroyed => Beacon is { Alive: false };

    private StreetOperation _spec;
    private readonly HashSet<string> _cleared = new();

    /// <summary>Operations have no campaign number; 0 is never a catalog entry.</summary>
    protected override int MissionNumber => 0;

    /// <inheritdoc/>
    protected override float Length => At(Spec.End) + 1;

    /// <inheritdoc/>
    protected override string IntroLine => Spec.Intro;

    /// <inheritdoc/>
    protected override string AbilityLabel => "Ability";

    /// <inheritdoc/>
    protected override string ScorePath => "res://assets/music/wardline/side-operation.ogg";

    /// <summary>The squad stays as the player left it in the world.</summary>
    protected override void PrepareSquad()
    {
    }

    /// <summary>Street position of a 2D X value; the hero starts two metres in.</summary>
    private float At(float x) => (x - Spec.Start) * Pixel + 2;

    /// <inheritdoc/>
    protected override bool HasEvent(string id) => _cleared.Contains(id);

    /// <inheritdoc/>
    protected override void CompleteEvent(string id) => _cleared.Add(id);

    /// <inheritdoc/>
    protected override void BuildMission()
    {
        for (int i = 0; i < Spec.Sentries.Length; i++)
        {
            Encounters.Add(new Encounter { Id = "sentry" + i, X = At(Spec.Sentries[i]), Health = i >= Spec.Strong ? 90 : 70, Members = new[] { (0f, false) } });
        }
        foreach (float x in Spec.Shrines)
            AddShrine(At(x));
        foreach (float x in Spec.Lasers)
            AddChild(new StreetHazard { Name = "Laser" + x, Hero = Hero, Position = new Vector3(At(x), 0, 0), Size = new Vector2(0.6f, HalfWidth * 2), Height = 2.2f, OnSeconds = 2, OffSeconds = 2.2f, WarningSeconds = 0.8f });
        foreach ((float x, float width) in Spec.Surges)
            AddChild(new StreetHazard { Name = "Surge" + x, Hero = Hero, Position = new Vector3(At(x), 0, 0), Size = new Vector2(width * Pixel, HalfWidth * 2), Height = 0.3f, OnSeconds = 2.4f, OffSeconds = 2, WarningSeconds = 0.8f });

        NeonCity.Sign(this, new Vector3(6, 3.6f, -5), Spec.Title, Cyan);
        StreetGate gate = AddGate("OperationGate", StreetGate.Kinds.Membrane, At(Spec.Gate), 0.4f);
        Beacon = new ShieldBeacon { Name = "OperationBeacon", Charges = 0, Position = new Vector3(At(Spec.Beacon), 0, -1.5f) };
        Beacon.Neutralized += gate.Open;
        AddChild(Beacon);
        float exit = At(Spec.Exit);
        NeonCity.Sign(this, new Vector3(exit, 3.6f, -5), T("GRIDLOCK3D_SIGN_EXIT", "EXTRACTION"), Gold);
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 1.8f, Height = 0.1f }, MaterialOverride = NeonCity.Glow(Gold), Position = new Vector3(exit, 0.05f, 0) });
    }

    /// <summary>Ends the operation at the exit, once the beacon is gone.</summary>
    protected override void UpdateMission()
    {
        if (!BeaconDestroyed || Mathf.Abs(Hero.Position.X - At(Spec.Exit)) >= 1.75f || Mathf.Abs(Hero.Position.Z) >= 2.5f)
            return;
        Halt(Spec.Completion);
        // Online play saves nothing yet, so there are no results to record.
        if (Net == null)
            AddChild(new OperationResults { OperationId = OperationId });
    }

    /// <inheritdoc/>
    protected override string Objective() =>
        BeaconDestroyed ? Spec.Leave : Hero.Position.X > At(Spec.Zone) ? Spec.Near : Spec.Approach;

    /// <summary>Operations have no memory fragments.</summary>
    protected override string FragmentLine(int number) => "";
}
