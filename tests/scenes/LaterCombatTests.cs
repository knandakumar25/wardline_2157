using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.MissionActions;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Real physics contacts and signature actions in the later campaign: bosses, gates, lasers, pods and phases.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class LaterCombatTests
{
    /// <summary>Releases input and frees the arenas.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Input.ActionRelease("right");
        Cleanup();
        CampaignProgress.PrepareMission(1);
    }

    /// <summary>A frozen arena with the real operative attack area and boss hurtbox.</summary>
    private static async Task<(Node2D Player, Node2D Boss, Node2D Holder)> Pair(string bossName)
    {
        var holder = Add(new Node2D());
        var player = GD.Load<PackedScene>("res://scenes/gameplay/palace_operative.tscn").Instantiate<Node2D>();
        holder.AddChild(player);
        Become(player, "Cyber Shogun");
        Checkpoint(player, new Vector2(100, 100));
        player.SetPhysicsProcess(false);
        var boss = New(bossName + "Boss2D");
        Set(boss, "Target", player);
        boss.Position = new Vector2(170, 100);
        holder.AddChild(boss);
        boss.SetPhysicsProcess(false);
        await Physics(2);
        return (player, boss, holder);
    }

    private static Node2D New(string type) =>
        (Node2D)Activator.CreateInstance(typeof(LaterCombatTests).Assembly.GetType("Wardline." + type, true));

    /// <summary>A melee swing damages the boss through its hurtbox.</summary>
    [GdUnit4.TestCase("IgnisColossus")]
    [GdUnit4.TestCase("AeroCenturion")]
    [GdUnit4.TestCase("SpireSentinel")]
    [GdUnit4.TestCase("NexusOverseer")]
    [GdUnit4.TestCase("BastionPraetor")]
    [GdUnit4.TestCase("VoidCommander")]
    public async Task MeleeContactsTheHurtbox(string name)
    {
        var (player, boss, _) = await Pair(name);
        double before = Number(boss, "CurrentHealth");
        Assert.That(((CollisionObject2D)boss).CollisionLayer, Is.EqualTo(2u));
        Call(player, "PerformPrimaryAttack");
        Assert.That(Number(boss, "CurrentHealth"), Is.LessThan(before));
    }

    /// <summary>A parried shot keeps its projectile and flies back into the boss that fired it.</summary>
    [GdUnit4.TestCase("IgnisColossus", "FoundrySlagBall2D")]
    [GdUnit4.TestCase("AeroCenturion", "AeroMissile2D")]
    [GdUnit4.TestCase("SpireSentinel", "SpirePlasmaBolt2D")]
    [GdUnit4.TestCase("NexusOverseer", "NexusPulseBolt2D")]
    [GdUnit4.TestCase("BastionPraetor", "PraetorPlasmaBolt2D")]
    [GdUnit4.TestCase("VoidCommander", "VoidPlasmaSlash2D")]
    public async Task ParryReturnsTheShot(string name, string shot)
    {
        var (player, boss, holder) = await Pair(name);
        boss.Position = new Vector2(390, 100);
        double before = Number(boss, "CurrentHealth");
        double vitals = Vitals(player);
        var reflected = new List<bool>();
        player.Connect("ParryDeflected", Callable.From((Node source) => reflected.Add(Flag(source, "Reflected"))));
        var projectile = New(shot);
        Set(projectile, "OwningBoss", boss);
        Set(projectile, "Direction", Vector2.Left);
        projectile.Position = new Vector2(160, 100);
        holder.AddChild(projectile);
        Ability(player);
        for (int frame = 0; frame < 100 && Number(boss, "CurrentHealth") >= before; frame++)
            await Physics();
        Assert.That(reflected, Is.EqualTo(new[] { true }));
        Assert.That(Number(boss, "CurrentHealth"), Is.LessThan(before));
        Assert.That(Vitals(player), Is.EqualTo(vitals));
    }

    /// <summary>A mission with its operatives unlocked.</summary>
    private static Node Mission(int number)
    {
        CampaignProgress.PrepareMission(number);
        return Load($"res://scenes/gameplay/level{number}.tscn");
    }

    private static Node2D Player(Node mission) => Get<Node2D>(mission, "Player");
    private static bool Evidence(Node mission, string id) => (bool)Call(mission, "HasActionEvidence", id);
    private static bool Commit(Node mission, string id) => (bool)Call(mission, "CommitObjective", id);

    /// <summary>Neither time nor the wrong signature opens the coolant gate.</summary>
    [GdUnit4.TestCase]
    public async Task CoolantGateNeedsOceanus()
    {
        Node mission = Mission(12);
        Seed(mission, "encounter:ingress1", "encounter:ingress2");
        Commit(mission, "ingress_secured");
        await Physics();
        Assert.That(Evidence(mission, "siphon_coolant_doused"), Is.False);
        Node2D player = Player(mission);
        Node gate = mission.GetNode("Actors/PowerSiphonCoolantGate");
        Checkpoint(player, new Vector2(4500, 554));
        Become(player, "Cyber Shogun");
        Ability(player);
        Assert.That(Flag(gate, "Cleared"), Is.False);
        Assert.That(Evidence(mission, "siphon_coolant_doused"), Is.False);
        // Recovery clears the abandoned ability window.
        Checkpoint(player, new Vector2(4500, 554));
        Become(player, "Oceanus");
        Ability(player);
        Assert.That(Flag(gate, "Cleared"), Is.True);
        Assert.That(Evidence(mission, "siphon_coolant_doused"), Is.True);
    }

    /// <summary>The phase boundary is earned by Mirage's blink across it.</summary>
    [GdUnit4.TestCase]
    public async Task PhaseBoundaryNeedsACrossing()
    {
        Node mission = Mission(12);
        Seed(mission, "encounter:ingress1", "encounter:ingress2");
        foreach (string id in new[] { "ingress_secured", "siphon_coolant_doused", "siphon_clamp_shattered" })
            Commit(mission, id);
        Seed(mission, "encounter:siphon1", "encounter:siphon2", "encounter:siphon3");
        Commit(mission, "siphon_grid_neutralized");
        Node2D player = Player(mission);
        Checkpoint(player, new Vector2(11690, 554));
        Become(player, "Mirage Blade");
        await Physics(2);
        Ability(player);
        await Physics(2);
        Assert.That(Evidence(mission, "laser_curtain_phased"), Is.True);
    }

    /// <summary>A code-built laser has a beam and collision.</summary>
    [GdUnit4.TestCase]
    public void CodeBuiltLasersAreReal()
    {
        Node laser = Mission(12).GetNode("Actors/VoidBarrierLaserGrid");
        Assert.That(laser.GetNode<CollisionShape2D>("HazardArea/CollisionShape2D").Shape, Is.Not.Null);
        Assert.That(laser.GetNode<Line2D>("BeamLine").Points, Has.Length.EqualTo(2));
        Assert.That(Flag(laser, "AlwaysActive"), Is.True);
    }

    /// <summary>Stages before the arena, seeded to isolate the boss fight; not a traversal claim.</summary>
    private static void SeedArena(Node mission)
    {
        foreach (string stage in new[]
        {
            "ingress_secured", "siphon_coolant_doused", "siphon_clamp_shattered", "siphon_grid_neutralized", "laser_curtain_phased",
            "cosmic_vent_absorbed", "barrier_corridor_cleared", "harmonic_lock_resonated", "cathedral_vault_scaled",
        })
        {
            foreach (string formation in new[] { "ingress1", "ingress2", "siphon1", "siphon2", "siphon3", "barrier1", "barrier2", "barrier3", "vault1", "vault2" })
                Seed(mission, "encounter:" + formation);
            Assert.That(Commit(mission, stage), Is.True, stage);
        }
    }

    /// <summary>Surya walks the whole heat footprint under protection.</summary>
    [GdUnit4.TestCase]
    public async Task SuryaWalksTheHeatFootprint()
    {
        Node mission = Mission(12);
        SeedArena(mission);
        Node2D player = Player(mission);
        Checkpoint(player, new Vector2(14590, 554));
        Become(player, "Surya Prime");
        await Physics(3);
        Ability(player);
        Assert.That(Evidence(mission, "cosmic_vent_absorbed"), Is.False);
        Input.ActionPress("right");
        await Physics(82);
        Input.ActionRelease("right");
        Assert.That(player.Position.X, Is.GreaterThan(14984.0f));
        Assert.That(Evidence(mission, "cosmic_vent_absorbed"), Is.True);
    }

    /// <summary>The gene pod takes the shipped attack binding once, and only after its defenders.</summary>
    [GdUnit4.TestCase(false)]
    [GdUnit4.TestCase(true)]
    public void GenePodAcceptsAttackOnce(bool controller)
    {
        Node mission = Mission(6);
        Checkpoint(Player(mission), new Vector2(4900, 554));
        Node pod = mission.GetNode("Actors/Pod1");
        Node manager = mission.GetNode("GameManager");
        double before = Number(manager, "Points");
        InputEvent binding = InputMap.ActionGetEvents("attack")
            .First(input => controller ? input is InputEventJoypadButton : input is InputEventKey);
        var press = (InputEvent)binding.Duplicate();
        press.Set("pressed", true);
        pod._Input(press);
        Assert.That(Number(manager, "Points"), Is.EqualTo(before));
        Seed(mission, "encounter:sump1", "encounter:sump2");
        Commit(mission, "sump_breach");
        Seed(mission, "encounter:incubate1");
        before = Number(manager, "Points");
        pod._Input(press);
        Assert.That(Number(manager, "Points"), Is.EqualTo(before + 1));
        pod._Input(press);
        Assert.That(Number(manager, "Points"), Is.EqualTo(before + 1));
    }

    /// <summary>Kills a support formation through its real damage and death callbacks.</summary>
    private static async Task ClearSupport(Node mission, string id)
    {
        Node encounter = mission.GetNode("Actors/Encounter_" + id);
        Assert.That(Flag(encounter, "Active"), Is.True, id);
        foreach (Node defender in encounter.GetChildren())
            if (defender.HasMethod("TakeDamage"))
                Damage(defender, 10000);
        await Physics(2);
        Assert.That(Flag(encounter, "Completed"), Is.True, id);
    }

    private static async Task Die(Node2D player)
    {
        Checkpoint(player, new Vector2(21000, 554));
        Call(player, "TakeDamage", 10000f, Vector2.Zero);
        await Seconds(1.1);
        await Physics(4);
    }

    /// <summary>
    /// The final boss holds each phase for its support, a retry restarts the fight without repaying rewards,
    /// a defeated boss stays dead and the terminal waits for the last guards.
    /// </summary>
    [GdUnit4.TestCase]
    public async Task FinalBossPhasesRetryAndTerminal()
    {
        Node mission = Mission(12);
        SeedArena(mission);
        Node2D player = Player(mission);
        Checkpoint(player, new Vector2(21000, 554));
        await Physics(4);
        Node Boss() => mission.GetNode("Actors/VoidCommanderBoss");
        async Task Hit()
        {
            Damage(Boss(), 10000);
            await Physics(4);
        }

        await Hit();
        Assert.That(Number(Boss(), "CurrentHealth"), Is.EqualTo(525.0));
        Assert.That(Number(Boss(), "CurrentPhase"), Is.EqualTo(1));
        Assert.That(Flag(Boss(), "PhaseBlocked"), Is.True);
        Assert.That(Flag(mission.GetNode("Actors/Encounter_boss2"), "Active"), Is.False);
        await ClearSupport(mission, "boss1");
        await Physics(4);
        Assert.That(Number(Boss(), "CurrentPhase"), Is.EqualTo(2));
        Assert.That(Flag(mission.GetNode("Actors/Encounter_boss2"), "Active"), Is.True);
        double earned = Number(mission.GetNode("GameManager"), "Points");

        await Die(player);
        Assert.That(Number(Boss(), "CurrentHealth"), Is.EqualTo(750.0));
        Assert.That(Number(Boss(), "CurrentPhase"), Is.EqualTo(1));
        Assert.That(HasEvent(mission, "void_commander_phase:1"), Is.False);
        await ClearSupport(mission, "boss1");
        await Hit();
        Assert.That(Number(mission.GetNode("GameManager"), "Points"), Is.EqualTo(earned));
        await ClearSupport(mission, "boss2");
        await Hit();
        await ClearSupport(mission, "boss3");
        Damage(Boss(), 10000);
        Assert.That(HasEvent(mission, "void_commander_phase:3"), Is.True);

        await Die(player);
        // A lingering death tween is fine; a living boss is not.
        if (mission.GetNodeOrNull("Actors/VoidCommanderBoss") is { } faded)
        {
            Assert.That(Flag(faded, "IsDying"), Is.True);
            Assert.That(Number(faded, "CurrentHealth"), Is.EqualTo(0.0));
        }
        Checkpoint(player, new Vector2(27200, 554));
        await Physics(3);
        var terminal = mission.GetNode<CanvasItem>("Actors/CoreContainmentTerminal");
        Assert.That(Flag(terminal, "Collected"), Is.False);
        Assert.That(terminal.Visible, Is.True);
        Checkpoint(player, new Vector2(26600, 554));
        await Physics(3);
        await ClearSupport(mission, "citadel_remnant1");
        Checkpoint(player, new Vector2(27200, 554));
        await Physics(3);
        Assert.That(Flag(terminal, "Collected"), Is.True);
    }
}
