using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// Each operative's signature ability clears only its own gate, and the timed defensive windows
/// (parry, phase, bulwark) change what damage is taken.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class SignatureAbilityTests
{
    private const int FireVent = 0, RubbleWall = 1, SonicLock = 2;

    /// <summary>Frees operatives and gates.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Cleanup();
        CampaignProgress.PrepareMission(1);
    }

    /// <summary>One operative in the tree, with the full squad unlocked.</summary>
    private static async Task<Node2D> Spawn(string operative)
    {
        CampaignProgress.PrepareMission(1);
        foreach (string name in new[] { "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade", "Surya Prime" })
            OperativeRoster.Current.Unlock(name);
        var player = Load<Node2D>("res://scenes/gameplay/palace_operative.tscn");
        await Frames();
        if (operative != "Cyber Shogun")
            Assert.That((bool)Call(player, "SwapOperative", operative), Is.True, operative);
        return player;
    }

    /// <summary>An ability gate of one kind.</summary>
    private static Node2D Gate(int kind, Vector2 at)
    {
        var gate = new AbilityGate();
        Set(gate, "Kind", System.Enum.ToObject(typeof(AbilityGate).GetProperty("Kind")?.PropertyType
            ?? typeof(AbilityGate).GetField("Kind").FieldType, kind));
        gate.Position = at;
        return Add(gate);
    }

    private static bool Cleared(Node gate) => Get<bool>(gate, "Cleared");
    private static double Vitals(Node player) =>
        System.Convert.ToDouble(Get<object>(player, "CurrentHealth")) + System.Convert.ToDouble(Get<object>(player, "CurrentShield"));
    private static void Ability(Node player) => Call(player, "TriggerSignatureAbility");
    private static void Hazard(Node player, float damage) => Call(player, "TakeDamage", damage, Vector2.Zero);
    private static void Ranged(Node player, float damage, Node source) => Call(player, "TakeDamageFrom", damage, Vector2.Zero, source);

    /// <summary>Each operative reports its own ability.</summary>
    [GdUnit4.TestCase("Cyber Shogun", "parry")]
    [GdUnit4.TestCase("Oceanus", "douse")]
    [GdUnit4.TestCase("Apex Titan", "slam")]
    [GdUnit4.TestCase("Aura Phoenicia", "resonate")]
    [GdUnit4.TestCase("Mirage Blade", "phase")]
    [GdUnit4.TestCase("Surya Prime", "bulwark")]
    public async Task AbilityTag(string operative, string tag) =>
        Assert.That(Get<object>(await Spawn(operative), "AbilityTag").ToString(), Is.EqualTo(tag));

    /// <summary>Titan's slam breaks rubble; Shogun's parry does not.</summary>
    [GdUnit4.TestCase]
    public async Task OnlyTitanBreaksRubble()
    {
        Node2D shogun = await Spawn("Cyber Shogun");
        Node2D rubble = Gate(RubbleWall, shogun.GlobalPosition + new Vector2(120, 40));
        Ability(shogun);
        Assert.That(Cleared(rubble), Is.False);
        Node2D titan = await Spawn("Apex Titan");
        titan.GlobalPosition = shogun.GlobalPosition;
        Ability(titan);
        Assert.That(Cleared(rubble), Is.True);
    }

    /// <summary>A slam out of range does nothing.</summary>
    [GdUnit4.TestCase]
    public async Task SlamOutOfRange()
    {
        Node2D titan = await Spawn("Apex Titan");
        Node2D rubble = Gate(RubbleWall, titan.GlobalPosition + new Vector2(900, 0));
        Ability(titan);
        Assert.That(Cleared(rubble), Is.False);
    }

    /// <summary>Oceanus douses a fire only when facing it.</summary>
    [GdUnit4.TestCase]
    public async Task OceanusMustFaceTheFire()
    {
        Node2D away = await Spawn("Oceanus");
        away.GetNode("Sprite2D").Set("flip_h", true);
        Node2D fire = Gate(FireVent, away.GlobalPosition + new Vector2(300, 40));
        Ability(away);
        Assert.That(Cleared(fire), Is.False);
        Node2D facing = await Spawn("Oceanus");
        facing.GlobalPosition = away.GlobalPosition;
        facing.GetNode("Sprite2D").Set("flip_h", false);
        Ability(facing);
        Assert.That(Cleared(fire), Is.True);
    }

    /// <summary>Phoenicia's pulse opens a sonic lock, even behind her.</summary>
    [GdUnit4.TestCase]
    public async Task PhoeniciaOpensTheSonicLock()
    {
        Node2D aura = await Spawn("Aura Phoenicia");
        Node2D door = Gate(SonicLock, aura.GlobalPosition + new Vector2(-200, 40));
        Ability(aura);
        Assert.That(Cleared(door), Is.True);
    }

    /// <summary>No other ability opens it.</summary>
    [GdUnit4.TestCase("Cyber Shogun")]
    [GdUnit4.TestCase("Oceanus")]
    [GdUnit4.TestCase("Apex Titan")]
    [GdUnit4.TestCase("Mirage Blade")]
    [GdUnit4.TestCase("Surya Prime")]
    public async Task OthersDoNotOpenTheSonicLock(string operative)
    {
        Node2D player = await Spawn(operative);
        Node2D door = Gate(SonicLock, player.GlobalPosition + new Vector2(100, 40));
        Ability(player);
        Assert.That(Cleared(door), Is.False);
    }

    /// <summary>Mirage's phase ignores hazards but not ranged fire.</summary>
    [GdUnit4.TestCase]
    public async Task MiragePhase()
    {
        Node2D mirage = await Spawn("Mirage Blade");
        var source = Own(new Node2D());
        Ability(mirage);
        Assert.That(Get<bool>(mirage, "IsPhased"), Is.True);
        double before = Vitals(mirage);
        Hazard(mirage, 40);
        Assert.That(Vitals(mirage), Is.EqualTo(before));
        Ranged(mirage, 40, source);
        Assert.That(Vitals(mirage), Is.LessThan(before));
    }

    /// <summary>Surya's bulwark absorbs hazards and ranged fire.</summary>
    [GdUnit4.TestCase]
    public async Task SuryaBulwark()
    {
        Node2D surya = await Spawn("Surya Prime");
        var source = Own(new Node2D());
        Ability(surya);
        Assert.That(Get<bool>(surya, "IsBulwarked"), Is.True);
        double before = Vitals(surya);
        Hazard(surya, 60);
        Ranged(surya, 60, source);
        Assert.That(Vitals(surya), Is.EqualTo(before));
    }

    /// <summary>Without a window, hazards hurt.</summary>
    [GdUnit4.TestCase]
    public async Task HazardsHurtWithoutAWindow()
    {
        Node2D surya = await Spawn("Surya Prime");
        double before = Vitals(surya);
        Hazard(surya, 30);
        Assert.That(Vitals(surya), Is.LessThan(before));
    }

    /// <summary>A parried ranged attack is reflected into the attacker.</summary>
    [GdUnit4.TestCase]
    public async Task ShogunParryReflects()
    {
        Node2D shogun = await Spawn("Cyber Shogun");
        var attacker = new PalaceObjective();
        Set(attacker, "Kind", "Beacon");
        Add(attacker);
        int deflected = 0;
        shogun.Connect("ParryDeflected", Callable.From((Node source) => deflected++));
        Ability(shogun);
        Assert.That(Get<bool>(shogun, "IsParrying"), Is.True);
        double before = Vitals(shogun);
        Ranged(shogun, 40, attacker);
        Assert.That(Vitals(shogun), Is.EqualTo(before));
        Assert.That(deflected, Is.EqualTo(1));
        Assert.That(System.Convert.ToDouble(Get<object>(attacker, "CurrentHealth")), Is.LessThan(210.0));
    }

    /// <summary>The cooldown blocks an immediate second use.</summary>
    [GdUnit4.TestCase]
    public async Task CooldownBlocksReuse()
    {
        Node2D titan = await Spawn("Apex Titan");
        int uses = 0;
        titan.Connect("AbilityUsed", Callable.From((string tag) => uses++));
        Ability(titan);
        Ability(titan);
        Assert.That(uses, Is.EqualTo(1));
        Assert.That(System.Convert.ToDouble(Get<object>(titan, "AbilityCooldownTimer")), Is.GreaterThan(0.0));
    }
}
