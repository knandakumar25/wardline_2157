using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Mission 2 played by calling its pieces: encounters, rescues, the battery, recovery and the ending.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WildfireGameplayTests
{
    /// <summary>Frees the mission.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    private static CyberShogun Player(Node mission) => mission.GetNode<CyberShogun>("Actors/CyberShogun");

    private static Node2D Actor(Node mission, string name) => mission.GetNode<Node2D>("Actors/" + name);

    private static WildfireEncounter Group(Node mission, string id) => mission.GetNode<WildfireEncounter>("Actors/Encounter_" + id);

    /// <summary>Kills everything an encounter has spawned.</summary>
    private static void Defeat(Node mission, string id)
    {
        var encounter = Group(mission, id);
        encounter.Activate();
        foreach (Node enemy in encounter.GetChildren())
            if (enemy.HasMethod("TakeDamage")) enemy.Call("TakeDamage", 1000f);
    }

    private static bool Ability(Node2D target, string tag, Vector2 origin) => (bool)Call(target, "ReceiveAbility", tag, origin, 1f);

    private static void Step(Node node, double delta = 0.016) => node._PhysicsProcess(delta);

    private static int Rounds() => SceneTest.Tree.GetNodesInGroup("wildfire_rounds").Count;

    private static void Fall(Node mission) => Player(mission).Position = new Vector2(Player(mission).Position.X, 3000);

    private static int Points(Node mission) => mission.GetNode<LevelScoreManager>("GameManager").Points;

    private static bool Flag(Node node, string name) => Get<bool>(node, name);

    private const string Level = "res://scenes/gameplay/level2.tscn";

    private static ConcreteWildfireMission Mission()
    {
        CampaignProgress.PrepareMission(2);
        var mission = Load<ConcreteWildfireMission>(Level);
        mission.GetNode<ConcreteWildfireIntro>("ConcreteWildfireIntro").Finish();
        return mission;
    }

    private static void Douse(Node2D fire) => Ability(fire, "douse", fire.Position + new Vector2(-180, -50));

    private static void Slam(Node2D wall) => Ability(wall, "slam", wall.Position + new Vector2(-120, -50));

    /// <summary>An encounter wakes when reached, and a cleared one never returns.</summary>
    [GdUnit4.TestCase]
    public async Task EncounterBoundariesAndNoRespawn()
    {
        var mission = Mission();
        var encounter = Group(mission, "road-parry");
        Assert.That(encounter.Active, Is.False);
        Player(mission).Position = new Vector2(800, 554);
        await Physics(2);
        Assert.That(encounter.Active, Is.True);
        Assert.That(Group(mission, "road-dash").Active, Is.False);
        Defeat(mission, "road-parry");
        await Frames();
        encounter.ResetIncomplete();
        encounter.Activate();
        Assert.That(encounter.Completed, Is.True);
        Assert.That(encounter.GetChildCount(), Is.EqualTo(0));
    }

    /// <summary>A rescue needs the fight won and the fire out, and then the route stays safe.</summary>
    [GdUnit4.TestCase]
    public void RescueRequiresCombatAndFire()
    {
        var mission = Mission();
        var fire = Actor(mission, "ResidentialRouteFire");
        var group = mission.GetNode<WildfireRescueGroup>("Actors/Rescue_residential");
        Douse(fire);
        Step(group, 0.1);
        Assert.That(group.RouteSecured, Is.False);
        Defeat(mission, "residential-route");
        Step(group, 0.1);
        Assert.That(group.RouteSecured, Is.True);
        Assert.That(Flag(fire, "PermanentlySafe"), Is.True);
        Step(fire, 12.0);
        Assert.That(Flag(fire, "Cleared"), Is.True);
        Step(group, 6.0);
        Step(group, 6.0);
        Assert.That(group.Evacuated, Is.True);
        Assert.That(mission.CivilianGroupsEvacuated, Is.EqualTo(1));
    }

    /// <summary>A traversal fire reignites, and other abilities do nothing to it.</summary>
    [GdUnit4.TestCase]
    public void TraversalFireReignites()
    {
        var mission = Mission();
        var fire = mission.GetNode<AbilityGate>("Actors/FireCorridor1");
        Assert.That(fire.SecureForEvacuation(), Is.False);
        Assert.That(Ability(fire, "slam", fire.Position), Is.False);
        Assert.That(Ability(fire, "douse", fire.Position + new Vector2(-200, -50)), Is.True);
        Step(fire, 8.1);
        Assert.That(fire.Cleared, Is.False);
    }

    /// <summary>The battery's relays drop its shield, and destroying it stops the artillery for good.</summary>
    [GdUnit4.TestCase]
    public void BatteryShieldRelayAndArtilleryStop()
    {
        var mission = Mission();
        var battery = Actor(mission, "SiegeBattery");
        var core = battery.GetNode<PalaceObjective>("Core");
        core.TakeDamage(1000f);
        Assert.That(core.CurrentHealth, Is.EqualTo(210f));
        var west = battery.GetNode<PalaceObjective>("Relay_west");
        west.TakeDamage(1000f);
        west.EmitSignal(PalaceObjective.SignalName.Neutralized);
        Assert.That(core.ShieldCharges, Is.EqualTo(1));
        Assert.That(Group(mission, "battery-reinforcements").Active, Is.True);
        battery.GetNode<PalaceObjective>("Relay_east").TakeDamage(1000f);
        Assert.That(core.Shielded, Is.False);
        core.TakeDamage(1000f);
        core.EmitSignal(PalaceObjective.SignalName.Neutralized);
        Assert.That(Flag(battery, "Destroyed"), Is.True);
        Assert.That(mission.Artillery.Stopped, Is.True);
        Assert.That(mission.ExtractionReady, Is.False);
    }

    /// <summary>Safe zones are refused, the target locks, and a fall cancels the strike.</summary>
    [GdUnit4.TestCase]
    public async Task ArtilleryLocksAndCancels()
    {
        var mission = Mission();
        var artillery = mission.Artillery;
        foreach (float x in new[] { 5400f, 5700f, 9800f, 15600f, 28300f })
            Assert.That(artillery.TryWarn(new Vector2(x, 554)), Is.False, $"{x}");
        Assert.That(artillery.TryWarn(new Vector2(2900, 554)), Is.True);
        Assert.That(artillery.WarningRemaining, Is.GreaterThanOrEqualTo(2f));
        var target = artillery.LockedTarget;
        var player = Player(mission);
        player.Position = new Vector2(3000, 554);
        Step(artillery, 0.1);
        Assert.That(artillery.LockedTarget, Is.EqualTo(target));
        Fall(mission);
        await Physics(2);
        Assert.That(artillery.WarningRemaining, Is.EqualTo(0f));
        Assert.That(player.Position.Y, Is.LessThan(1000f));
    }

    /// <summary>A restarted group does not pay again.</summary>
    [GdUnit4.TestCase]
    public async Task RecoveryRestartsWithoutDuplicateRewards()
    {
        var mission = Mission();
        var encounter = Group(mission, "road-dash");
        encounter.Activate();
        encounter.GetChild(0).Call("TakeDamage", 1000f);
        int points = Points(mission);
        Fall(mission);
        await Physics(2);
        encounter.Activate();
        encounter.GetChild(0).Call("TakeDamage", 1000f);
        Assert.That(Points(mission), Is.EqualTo(points));
    }

    /// <summary>Recruits stand before their gates and prompts follow the device in use.</summary>
    [GdUnit4.TestCase]
    public void RecruitsPrecedeGatesAndPromptsFollowInput()
    {
        var mission = Mission();
        var recruit = mission.GetNode<RecruitBeat>("Actors/OceanusJoins");
        Assert.That(recruit.Position.X, Is.LessThan(Actor(mission, "FireCorridor1").Position.X));
        Assert.That(Actor(mission, "TitanJoins").Position.X, Is.LessThan(Actor(mission, "TitanPracticeRubble").Position.X));
        recruit.Trigger();
        recruit._Input(new InputEventJoypadButton { Pressed = true, ButtonIndex = JoyButton.Y });
        Step(recruit, 0.01);
        string binding = Autoload<Node>("InputPromptService").Call("GetBindingForDevice", "squad_next", true).AsString();
        string prompt = Get<string>(mission, "PromptText");
        Assert.That(prompt, Does.Contain(InputGlyphText.ToPlain(binding)).And.Not.Contain("press Q"));
        recruit._Input(new InputEventScreenTouch { Pressed = true });
        Step(recruit, 0.01);
        Assert.That(Get<string>(mission, "PromptText"), Does.Contain("Ability"));
    }

    /// <summary>The exit refuses an unfinished mission.</summary>
    [GdUnit4.TestCase]
    public async Task ExtractionRejectsIncompleteMission()
    {
        var mission = Mission();
        Player(mission).Position = new Vector2(35100, 554);
        await Physics(2);
        Assert.That(Flag(mission, "MissionComplete"), Is.False);
        Assert.That(mission.ExtractionReady, Is.False);
    }

    /// <summary>Falls, waits for the recovery and checks the player is back.</summary>
    private static async Task FallAndRecover(Node mission)
    {
        Fall(mission);
        await Physics(2);
        Assert.That(Player(mission).Position.Y, Is.LessThan(1000f));
    }

    /// <summary>The whole chain keeps its progress through a fall after every milestone.</summary>
    [GdUnit4.TestCase]
    public async Task ObjectiveChainSurvivesRecoveryAtEveryMilestone()
    {
        var mission = Mission();
        var player = Player(mission);
        await FallAndRecover(mission);
        Assert.That(OperativeRoster.Current.Unlocked().Count, Is.EqualTo(1));
        mission.GetNode<RecruitBeat>("Actors/OceanusJoins").Trigger();
        await FallAndRecover(mission);
        Assert.That(OperativeRoster.Current.IsUnlocked("Oceanus"), Is.True);
        foreach (var (id, route, fireName) in new[] { ("residential", "residential-route", "ResidentialRouteFire"), ("overpass", "overpass-exit", "OverpassRouteFire") })
        {
            Defeat(mission, route);
            var fire = Actor(mission, fireName);
            Douse(fire);
            var group = mission.GetNode<WildfireRescueGroup>("Actors/Rescue_" + id);
            Step(group, 6.0);
            await FallAndRecover(mission);
            Assert.That(group.Evacuated, Is.True, id);
            Assert.That(Flag(fire, "PermanentlySafe"), Is.True, id);
        }
        Assert.That(mission.CivilianGroupsEvacuated, Is.EqualTo(2));
        player.Position = new Vector2(16000, 554);
        Step(mission, 0.01);
        await FallAndRecover(mission);
        Assert.That(player.Position.X, Is.EqualTo(16000f).Within(2f));
        int count = 0;
        foreach (string id in new[] { "street", "tower", "courtyard" })
        {
            Defeat(mission, "spire-" + id);
            Step(mission, 0.01);
            var spire = mission.GetNode<PalaceObjective>($"Actors/BiometricSpire{++count}");
            spire.TakeDamage(1000f);
            spire.EmitSignal(PalaceObjective.SignalName.Neutralized);
            await FallAndRecover(mission);
            Assert.That(mission.SpiresDisabled, Is.EqualTo(count));
        }
        Assert.That(mission.MembraneOpen, Is.True);
        mission.GetNode<RecruitBeat>("Actors/TitanJoins").Trigger();
        await FallAndRecover(mission);
        Assert.That(OperativeRoster.Current.IsUnlocked("Apex Titan"), Is.True);
        foreach (string name in new[] { "TitanPracticeRubble", "DefendedRubble" })
        {
            var barrier = mission.GetNode<AbilityGate>("Actors/" + name);
            Slam(barrier);
            await FallAndRecover(mission);
            Assert.That(barrier.Cleared, Is.True, name);
        }
        var battery = Actor(mission, "SiegeBattery");
        foreach (string name in new[] { "Relay_west", "Relay_east" })
        {
            var relay = battery.GetNode<PalaceObjective>(name);
            relay.TakeDamage(1000f);
            await FallAndRecover(mission);
            Assert.That(relay.Collected, Is.True, name);
        }
        battery.GetNode<PalaceObjective>("Core").TakeDamage(1000f);
        await FallAndRecover(mission);
        Assert.That(Flag(battery, "Destroyed"), Is.True);
        Assert.That(mission.Artillery.Stopped, Is.True);
        Slam(Actor(mission, "MembraneRubble"));
        Defeat(mission, "extraction-guard");
        Step(Actor(mission, "Rescue_extraction"), 6.0);
        await FallAndRecover(mission);
        Assert.That((mission.CivilianGroupsEvacuated, mission.ExtractionReady), Is.EqualTo((3, true)));
        foreach (string id in new[] { "road-parry", "road-dash", "residential-roofs", "overpass-center", "compound-approach" })
            Assert.That(mission.HasCombatEvent("encounter:" + id), Is.False, id);
        var score = mission.GetNode<LevelScoreManager>("GameManager");
        score.Points = 150;
        player.EmitSignal(CyberShogun.SignalName.ComboChanged, 4);
        player.Position = new Vector2(35100, 554);
        Step(mission, 0.01);
        Step(mission, 0.01);
        Assert.That(Flag(mission, "MissionComplete"), Is.True);
        await Frames();
        var overlay = mission.GetNode<WildfireAftermath>("WildfireAftermath");
        overlay.SetProcess(false);
        Assert.That(mission.FindChildren("WildfireAftermath", "", false, false).Count, Is.EqualTo(1));
        Assert.That(player.CanProcess(), Is.False);
        Assert.That(mission.GetNode("CanvasLayer/PauseMenu").CanProcess(), Is.False);
        Assert.That(mission.GetNode<CanvasLayer>("MissionHUD").Visible, Is.False);
        Assert.That(mission.GetNode<AudioStreamPlayer>("AudioStreamPlayer").Playing, Is.False);
        var frozen = player.Position;
        float health = player.CurrentHealth;
        await Physics(5);
        Assert.That((player.Position, player.CurrentHealth), Is.EqualTo((frozen, health)));
        score.Points = 999;
        player.EmitSignal(CyberShogun.SignalName.ComboChanged, 20);
        overlay.Finish();
        overlay.Finish();
        await Frames(2);
        var card = mission.GetNode("CyberVictoryScorecard");
        Assert.That(card.GetNode<CanvasItem>("RootPanel").Visible, Is.True);
        Assert.That(card.GetNode<Label>("RootPanel/MainVBox/StatsGrid/ScoreLabel").Text, Does.Contain("150 PTS"));
        Assert.That(card.GetNode<Label>("RootPanel/MainVBox/StatsGrid/ComboLabel").Text, Does.Contain("4x STRIKE"));
        Assert.That(card.GetNode<CanvasItem>("RootPanel/MainVBox/ContinueBtn").Visible, Is.True);
    }

    /// <summary>Defeat clears rounds and warnings and restarts the unfinished group.</summary>
    [GdUnit4.TestCase]
    public async Task DefeatCancelsProjectilesAndRestarts()
    {
        var mission = Mission();
        var encounter = Group(mission, "road-parry");
        encounter.Activate();
        mission.LaunchRound(new Vector2(1000, 550), Vector2.Right, encounter.GetChild<WildfireGunner>(0));
        mission.Artillery.TryWarn(new Vector2(2900, 554));
        Player(mission).TakeDamage(10000f, Vector2.Zero);
        Assert.That(mission.GameplaySuspended, Is.True);
        Assert.That(mission.Artillery.WarningRemaining, Is.EqualTo(0f));
        await Seconds(1.1);
        Assert.That(mission.GameplaySuspended, Is.False);
        Assert.That(Player(mission).CurrentHealth, Is.GreaterThan(0f));
        Assert.That(Rounds(), Is.EqualTo(0));
        Assert.That(encounter.Active, Is.False);
        Assert.That(Flag(mission, "ArrivalActive"), Is.False);
    }

    /// <summary>A gunner's round can be parried, and cover stops it.</summary>
    [GdUnit4.TestCase]
    public async Task GunnerRoundParryAndCover()
    {
        var mission = Mission();
        var player = Player(mission);
        var encounter = Group(mission, "road-parry");
        encounter.Activate();
        var gunner = encounter.GetChild<WildfireGunner>(0);
        player.Position = new Vector2(800, 554);
        Call(player, "TriggerSignatureAbility");
        float health = player.CurrentHealth;
        mission.LaunchRound(new Vector2(790, 554), Vector2.Right, gunner);
        await Physics(4);
        Assert.That(gunner.Health, Is.EqualTo(35f));
        Assert.That(player.CurrentHealth, Is.EqualTo(health));
        mission.LaunchRound(new Vector2(880, 550), Vector2.Right, gunner);
        await Physics(5);
        Assert.That(Rounds(), Is.EqualTo(0));
    }

    /// <summary>Nothing runs until the arrival film hands over.</summary>
    [GdUnit4.TestCase]
    public void SystemsWaitForTheArrivalHandoff()
    {
        var mission = Load<ConcreteWildfireMission>(Level);
        var encounter = Group(mission, "road-parry");
        var artillery = mission.Artillery;
        var rescue = mission.GetNode<WildfireRescueGroup>("Actors/Rescue_residential");
        Assert.That(encounter.CanProcess() || artillery.CanProcess() || rescue.CanProcess(), Is.False);
        Assert.That(encounter.GetChildCount(), Is.EqualTo(0));
        var film = mission.GetNode<ConcreteWildfireIntro>("ConcreteWildfireIntro");
        film.Seek(60.0);
        film._Process(0.1);
        Assert.That(Flag(mission, "ArrivalActive"), Is.False);
        Assert.That(encounter.CanProcess() && artillery.CanProcess() && rescue.CanProcess(), Is.True);
        Assert.That(encounter.Active || rescue.RouteSecured, Is.False);
    }

    /// <summary>The overpass checkpoint needs the shelter made safe first.</summary>
    [GdUnit4.TestCase]
    public void OverpassCheckpointNeedsSafety()
    {
        var mission = Mission();
        var shrine = Actor(mission, "ShrineOverpass");
        Player(mission).Position = new Vector2(16000, 554);
        Step(mission, 0.01);
        Assert.That(Flag(shrine, "Activated"), Is.False);
        Defeat(mission, "overpass-exit");
        Douse(Actor(mission, "OverpassRouteFire"));
        Step(Actor(mission, "Rescue_overpass"), 0.1);
        Step(mission, 0.01);
        Assert.That(Flag(shrine, "Activated"), Is.True);
    }

    /// <summary>A gunner warns, fires three rounds and recovers.</summary>
    [GdUnit4.TestCase]
    public async Task GunnerWarnsBurstsAndRecovers()
    {
        var mission = Mission();
        var encounter = Group(mission, "road-parry");
        encounter.Activate();
        var gunner = encounter.GetChild<WildfireGunner>(0);
        Player(mission).Position = new Vector2(1200, 554);
        await Physics(2);
        Step(gunner, 1.3);
        Assert.That(gunner.State, Is.EqualTo("aim"));
        Assert.That(Rounds(), Is.EqualTo(0));
        Step(gunner, 1.2);
        Step(gunner, 0.23);
        Step(gunner, 0.23);
        Assert.That(gunner.State, Is.EqualTo("recovery"));
        Assert.That(Rounds(), Is.EqualTo(3));
    }
}
