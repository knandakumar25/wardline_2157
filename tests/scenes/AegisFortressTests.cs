using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.MissionActions;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// Mission 4's fortress in the real scene. Seeded objectives stand in for play before each check; the ability
/// checks drive the real controller.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class AegisFortressTests
{
    private static readonly string[] BeforeGun =
    {
        "encounter:s1-3", "interlock:approach", "encounter:s2-1", "encounter:s2-2", "recruit:surya", "lesson:bulwark",
        "crossing:bulwark", "encounter:s3-3", "coolant:intake", "encounter:s4-3",
    };

    /// <summary>Frees the mission.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Cleanup();
        CampaignProgress.PrepareMission(1);
    }

    /// <summary>The real mission after its arrival.</summary>
    private static async Task<Node> Mission()
    {
        CampaignProgress.PrepareMission(4);
        Node mission = Load("res://scenes/gameplay/level4.tscn");
        Call(mission.GetNode("ShatteredAegisIntro"), "Finish");
        await Frames(2);
        return mission;
    }

    private static Node2D Player(Node mission) => mission.GetNode<Node2D>("Actors/CyberShogun");
    private static Node Crossing(Node mission) => mission.GetNode("Actors/CrossingControl");
    private static object Boss(Node mission) => Get<object>(mission, "Boss");

    private static void MoveAndTick(Node mission, float x, float y)
    {
        Player(mission).Position = new Vector2(x, y);
        Tick(mission);
    }

    /// <summary>Enters the arena after its exact dependencies, through the real trigger.</summary>
    private static Node2D Arena(Node mission)
    {
        Seed(mission, BeforeGun);
        Seed(mission, "guns:western", "lesson:blink", "encounter:s5-3", "curtain:inner");
        MoveAndTick(mission, 21100, 554);
        MoveAndTick(mission, 22000, 554);
        var boss = (Node2D)Boss(mission);
        boss.SetPhysicsProcess(false);
        return boss;
    }

    private static void Advance(object controller, double delta) => Call(controller, "Tick", delta);

    /// <summary>A full warned volley and floor strike, leaving the core exposed.</summary>
    private static void Expose(object controller)
    {
        foreach (double delta in new[] { 1.2, 1.8, 1.1, 0.31 })
            Advance(controller, delta);
    }

    /// <summary>Both gun routes use real gates, after the defenders and only once.</summary>
    [GdUnit4.TestCase("GunCoolant")]
    [GdUnit4.TestCase("MaintenanceBreach")]
    public async Task GunRoutes(string route)
    {
        Node mission = await Mission();
        var gate = mission.GetNode<Node2D>("Actors/" + route);
        string tag = Text(gate, "RequiredTag");
        Vector2 origin = gate.Position + new Vector2(-150, -46);
        Assert.That(Receive(gate, tag, origin), Is.False);
        Seed(mission, BeforeGun);
        Assert.That(Receive(gate, tag, origin), Is.True);
        Assert.That(HasEvent(mission, "guns:western"), Is.True);
        Assert.That(Receive(gate, tag, origin), Is.False);
    }

    /// <summary>Walking the vent fails; Surya's bulwark across the whole footprint succeeds.</summary>
    [GdUnit4.TestCase]
    public async Task ProtectedCrossing()
    {
        Node mission = await Mission();
        Seed(mission, "encounter:s1-3", "interlock:approach", "encounter:s2-1", "encounter:s2-2");
        Call(mission.GetNode("Actors/SuryaJoins"), "Trigger");
        Tick(mission);
        Node2D player = Player(mission);
        foreach (float x in new[] { 6770f, 6860f, 7020f })
            MoveAndTick(mission, x, 554);
        Assert.That(HasEvent(mission, "lesson:bulwark"), Is.False);
        Call(player, "SwapOperative", "Surya Prime");
        MoveAndTick(mission, 6770, 554);
        Ability(player);
        Assert.That(Flag(player, "IsBulwarked"), Is.True);
        MoveAndTick(mission, 6860, 554);
        MoveAndTick(mission, 7020, 554);
        Assert.That(HasEvent(mission, "lesson:bulwark"), Is.True);
    }

    /// <summary>Blink counts only as a real forward crossing of the practice beam.</summary>
    [GdUnit4.TestCase]
    public async Task BlinkNeedsACrossing()
    {
        Node mission = await Mission();
        Seed(mission, BeforeGun);
        Seed(mission, "guns:western");
        Node2D player = Player(mission);
        Call(player, "SwapOperative", "Mirage Blade");
        MoveAndTick(mission, 17000, 54);
        Ability(player);
        Assert.That(HasEvent(mission, "lesson:blink"), Is.False);
        Zero(player, "AbilityCooldownTimer");
        MoveAndTick(mission, 17290, 54);
        Ability(player);
        Assert.That(player.Position.X, Is.GreaterThan(17430.0f));
        Assert.That(HasEvent(mission, "lesson:blink"), Is.True);
    }

    /// <summary>Huge hits stop at each phase boundary, pylons shield the core, and defeat still needs the crossing.</summary>
    [GdUnit4.TestCase]
    public async Task PhasesClampAndPylonsShield()
    {
        Node mission = await Mission();
        Node2D boss = Arena(mission);
        object controller = Get<object>(mission, "Fortress");
        double Health() => Number(boss, "CurrentHealth");
        Damage(boss, 10000);
        Assert.That(Health(), Is.EqualTo(300.0));
        Expose(controller);
        Assert.That(Flag(controller, "Exposed"), Is.True);
        Assert.That(SceneTest.Tree.GetNodesInGroup("aegis_projectiles").Count(node => !node.IsQueuedForDeletion()), Is.EqualTo(0));
        Damage(boss, 10000);
        Assert.That(Health(), Is.EqualTo(200.0));
        Assert.That(Number(boss, "CurrentPhase"), Is.EqualTo(2));
        Assert.That(Flag(controller, "Shielded"), Is.True);
        Call(boss, "TakeReflectedDamage", 10000f);
        Assert.That(Health(), Is.EqualTo(200.0));
        BreakPylons(mission);
        Advance(controller, 0.01);
        Assert.That(Flag(controller, "Exposed"), Is.True);
        Damage(boss, 10000);
        Assert.That(Health(), Is.EqualTo(100.0));
        Assert.That(Number(boss, "CurrentPhase"), Is.EqualTo(3));
        Assert.That(Flag(controller, "Shielded"), Is.False);
        Expose(controller);
        Damage(boss, 10000);
        Assert.That(Flag(mission, "BossDefeated"), Is.True);
        Node wall = mission.GetNode("PalaceGeometry/BorderWall");
        Assert.That(Flag(wall, "IsOpen"), Is.False);
        Damage(Crossing(mission), 1);
        Tick(mission);
        Assert.That(Flag(wall, "IsOpen"), Is.True);
        Assert.That(Flag(mission, "MissionComplete"), Is.False);
        await Physics(2);
        Assert.That(Crossing(mission).GetNode<CollisionObject2D>("Hurtbox").CollisionLayer, Is.EqualTo(0u));
        MoveAndTick(mission, Player(mission).Position.X, 3000);
        Assert.That(Flag(mission, "BossDefeated"), Is.True);
        Assert.That(Boss(mission), Is.Null);
    }

    private static void BreakPylons(Node mission)
    {
        foreach (Node node in mission.GetNode("Actors").GetChildren())
            if (node.Name.ToString().StartsWith("ArenaPylon"))
                Damage(node, 10000);
    }

    /// <summary>A death in any phase restarts the boss at full health and keeps objectives without replaying arrival.</summary>
    [GdUnit4.TestCase(1)]
    [GdUnit4.TestCase(2)]
    [GdUnit4.TestCase(3)]
    public async Task RecoveryResetsTheBoss(int phase)
    {
        Node mission = await Mission();
        Node2D boss = Arena(mission);
        object controller = Get<object>(mission, "Fortress");
        if (phase >= 2)
        {
            Expose(controller);
            Damage(boss, 1000);
        }
        if (phase == 3)
        {
            BreakPylons(mission);
            Advance(controller, 0.01);
            Damage(boss, 1000);
        }
        Node2D player = Player(mission);
        Checkpoint(player, player.Position);
        Call(player, "TakeDamageFrom", 10000f, Vector2.Zero, boss);
        Assert.That(Boss(mission), Is.Null);
        foreach (Node actor in mission.GetNode("Actors").FindChildren("*", "", true, false))
            Assert.That(actor.CanProcess(), Is.False, actor.Name.ToString());
        Assert.That(HasEvent(mission, "curtain:inner"), Is.True);
        Assert.That(Flag(mission, "ArrivalActive"), Is.False);
        await Seconds(1.05);
        Assert.That(player.Position.X, Is.EqualTo(21100.0f));
        Node2D again = Arena(mission);
        Assert.That(Number(again, "CurrentPhase"), Is.EqualTo(1));
        Assert.That(Number(again, "CurrentHealth"), Is.EqualTo(300.0));
    }

    /// <summary>Real missiles: parry sends them home, bulwark absorbs, blink does not protect, a dodge misses.</summary>
    [GdUnit4.TestCase("parry", "Cyber Shogun", "parry")]
    [GdUnit4.TestCase("bulwark", "Surya Prime", "bulwark")]
    [GdUnit4.TestCase("blink", "Mirage Blade", "phase")]
    [GdUnit4.TestCase("dodge", "Oceanus", "douse")]
    public async Task MissileDefences(string defence, string operative, string tag)
    {
        Node mission = await Mission();
        Node2D boss = Arena(mission);
        Node2D player = Player(mission);
        OperativeRoster.Current.Unlock("Surya Prime");
        Zero(player, "SwapCooldownTimer");
        Call(player, "SwapOperative", operative);
        Checkpoint(player, new Vector2(22200, 554));
        player.SetPhysicsProcess(false);
        Zero(player, "AbilityCooldownTimer");
        if (defence != "dodge")
            Ability(player);
        boss.Position = player.Position + new Vector2(250, 0);
        Assert.That(Text(player, "AbilityTag"), Is.EqualTo(tag));
        double before = Vitals(player);
        var missile = GD.Load<PackedScene>("res://scenes/gameplay/cyber_boss_missile_2d.tscn").Instantiate<Node2D>();
        Set(missile, "OwningBoss", boss);
        Set(missile, "Direction", Vector2.Right);
        Call(mission, "AddBossProjectile", missile, player.Position + new Vector2(-40, defence == "dodge" ? -150 : 0));
        await Physics(80);
        if (defence == "parry")
            Assert.That(Number(boss, "CurrentHealth"), Is.EqualTo(265.0));
        else if (defence == "blink")
            Assert.That(Vitals(player), Is.LessThan(before));
        else
            Assert.That(Vitals(player), Is.EqualTo(before));
    }

    /// <summary>Checkpoints keep the ledger, and a defeated Voss never returns.</summary>
    [GdUnit4.TestCase]
    public async Task CheckpointsKeepProgress()
    {
        Node mission = await Mission();
        Seed(mission, BeforeGun);
        Seed(mission, "guns:western", "lesson:blink", "encounter:s5-3", "curtain:inner", "boss:voss");
        Node2D player = Player(mission);
        foreach (var checkpoint in new Vector2[] { new(3950, 554), new(7850, 554), new(11900, 554), new(16850, -46), new(20750, 554), new(21100, 554), new(25100, 554) })
        {
            MoveAndTick(mission, checkpoint.X, checkpoint.Y);
            Vector2 saved = Get<Vector2>(mission, "CheckpointPosition");
            Assert.That(saved.X, Is.EqualTo(checkpoint.X));
            MoveAndTick(mission, player.Position.X, 3000);
            Assert.That(player.Position.X, Is.EqualTo(saved.X));
            Assert.That(Flag(mission, "BossDefeated"), Is.True);
            Assert.That(HasEvent(mission, "lesson:bulwark"), Is.True);
            Assert.That(Boss(mission), Is.Null);
            await Frames();
        }
    }

    /// <summary>Extraction completes once, freezes every actor and offers Continue and Replay.</summary>
    [GdUnit4.TestCase]
    public async Task ExtractionFreezesTheMission()
    {
        Node mission = await Mission();
        Seed(mission, BeforeGun);
        Seed(mission, "guns:western", "lesson:blink", "encounter:s5-3", "curtain:inner", "boss:voss");
        Damage(Crossing(mission), 1);
        MoveAndTick(mission, 27700, 554);
        Tick(mission);
        Assert.That(Flag(mission, "MissionComplete"), Is.True);
        Node results = mission.GetNode("CyberVictoryScorecard/RootPanel/MainVBox");
        Assert.That(results.GetNode<Label>("TitleLabel").Text, Is.EqualTo("ACT I COMPLETE"));
        Assert.That(results.GetNode<CanvasItem>("ContinueBtn").Visible, Is.True);
        Assert.That(results.GetNode<CanvasItem>("ButtonsHBox/ReplayBtn").Visible, Is.True);
        foreach (Node actor in mission.GetNode("Actors").FindChildren("*", "", true, false))
            Assert.That(actor.CanProcess(), Is.False, actor.Name.ToString());
        Assert.That(mission.GetNode<AudioStreamPlayer>("AudioStreamPlayer").Playing, Is.False);
    }

    /// <summary>The exposed core stays where it is and takes a real melee hit.</summary>
    [GdUnit4.TestCase]
    public async Task ExposedCoreTakesMelee()
    {
        Node mission = await Mission();
        Node2D boss = Arena(mission);
        object controller = Get<object>(mission, "Fortress");
        Expose(controller);
        Vector2 target = boss.Position;
        Node2D player = Player(mission);
        Checkpoint(player, target + new Vector2(-65, 39));
        Advance(controller, 0.01);
        Assert.That(boss.Position, Is.EqualTo(target));
        await Physics(2);
        Call(player, "PerformPrimaryAttack");
        Assert.That(Number(boss, "CurrentHealth"), Is.LessThan(300.0));
    }

    /// <summary>Pause freezes the fortress speech, and missing voice never changes objectives.</summary>
    [GdUnit4.TestCase]
    public async Task PauseAndMissingVoice()
    {
        Node mission = await Mission();
        Node scheduler = mission.GetNode("AegisDialogue");
        Call(scheduler, "Cancel");
        Node queue = mission.GetNode("MissionSpeechQueue");
        Set(queue, "AudioDirectoryOverride", "res://missing-aegis-voice/");
        Call(mission, "QueueBeat", "practice");
        await Frames();
        Assert.That(queue.GetNode<AudioStreamPlayer>("EnglishSpeech").Playing, Is.False);
        SceneTest.Tree.Paused = true;
        Assert.That(scheduler.CanProcess(), Is.False);
        Assert.That(HasEvent(mission, "lesson:bulwark"), Is.False);
        SceneTest.Tree.Paused = false;
    }
}
