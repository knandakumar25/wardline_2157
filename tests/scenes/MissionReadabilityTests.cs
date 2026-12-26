using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.MissionActions;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Contextual teaching, objective wording, rescue status and encounter retirement in Missions 1 to 3.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class MissionReadabilityTests
{
    /// <summary>Frees the mission.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Cleanup();
        CampaignProgress.PrepareMission(1);
    }

    private static InputEventKey Q() => new() { PhysicalKeycode = Key.Q, Pressed = true };

    /// <summary>A fresh mission on keyboard prompts with its arrival skipped.</summary>
    private static Node Mission(int level)
    {
        Call(Autoload<Node>("InputPromptService"), "ObserveInput", Q());
        CampaignProgress.PrepareMission(level);
        Node mission = Load($"res://scenes/gameplay/level{level}.tscn");
        if (level == 2)
            Call(mission.GetNode("ConcreteWildfireIntro"), "Finish");
        if (level == 3)
            Call(mission.GetNode("NeonRustIntro"), "Finish");
        return mission;
    }

    private static Node2D Player(Node mission) => mission.GetNode<Node2D>("Actors/CyberShogun");
    private static double Points(Node mission) => Number(mission.GetNode("GameManager"), "Points");

    /// <summary>Activates a formation and kills its members through their real callbacks.</summary>
    private static void Defeat(Node mission, string id)
    {
        Node encounter = mission.GetNode("Actors/Encounter_" + id);
        Call(encounter, "Activate");
        foreach (Node enemy in encounter.GetChildren())
            if (!enemy.IsQueuedForDeletion() && enemy.HasMethod("TakeDamage"))
                Damage(enemy, 1000);
    }

    private static void Fall(Node mission)
    {
        Node2D player = Player(mission);
        player.Position = new Vector2(player.Position.X, 3000);
        Tick(mission);
    }

    /// <summary>The lantern instruction stays until a shot is really deflected.</summary>
    [GdUnit4.TestCase]
    public void LanternInstructionRequiresDeflection()
    {
        Node mission = Mission(1);
        Node2D player = Player(mission);
        var hint = mission.GetNode<RichTextLabel>("MissionHUD/HUDRoot/LanternInstruction");
        player.Position = new Vector2(2100, 450);
        Call(mission.GetNode("Actors/ParryLesson"), "Trigger");
        Assert.That(Text(mission, "PromptText"), Does.Contain("press Q"));
        Ability(player);
        mission._Process(0.1);
        Assert.That(hint.Visible, Is.True);
        Assert.That(hint.Text, Does.Contain("as a sentry shot lands"));
        Call(player, "TakeDamageFrom", 18f, Vector2.Zero, mission.GetNode("Actors/PurgeSentry02"));
        mission._Process(0.1);
        Assert.That(hint.Text, Does.Contain("DEFLECTION CONFIRMED"));
        mission._Process(3.1);
        Assert.That(hint.Visible, Is.False);
        player.Position = new Vector2(3200, player.Position.Y);
        mission._Process(0.1);
        Assert.That(hint.Visible, Is.False);
        Assert.That(mission.GetNode<CanvasItem>("PalaceGeometry/ArchiveRoofSign").Visible, Is.True);
        Assert.That(mission.GetNode<CanvasItem>("PalaceGeometry/ArchiveDescentSign").Visible, Is.True);
    }

    /// <summary>Beacon charges, binding names and the sealed blade stay right across a recovery.</summary>
    [GdUnit4.TestCase]
    public void BeaconStateAndRecoveryGuidance()
    {
        Node mission = Mission(1);
        Node2D player = Player(mission);
        Node beacon = mission.GetNode("Actors/DemolitionBeacon");
        Node blade = mission.GetNode("Actors/DataBlade");
        string Objective()
        {
            Tick(mission);
            return Text(mission, "CurrentObjective");
        }

        player.Position = new Vector2(7150, -46);
        Assert.That(Objective(), Does.Contain("2 CHARGES").And.Not.Contain("Destroy"));
        Assert.That(Flag(blade, "Sealed"), Is.True);
        mission._Input(Q());
        Assert.That(Objective(), Does.Contain("PARRY: Q"));
        mission._Input(new InputEventJoypadButton { ButtonIndex = JoyButton.Y, Pressed = true });
        string pad = Call(Autoload<Node>("InputPromptService"), "GetBindingForDevice", "karate", true).ToString();
        Assert.That(Objective(), Does.Contain("PARRY: " + pad));
        mission._Input(new InputEventScreenTouch());
        Assert.That(Objective(), Does.Contain("PARRY: Ability"));
        player.Position = new Vector2(8300, -106);
        Ability(player);
        Call(player, "TakeDamageFrom", 18f, Vector2.Zero, mission.GetNode("Actors/PurgeSentry09"));
        Assert.That(Number(beacon, "ShieldCharges"), Is.EqualTo(1));
        Fall(mission);
        player.Position = new Vector2(7150, -46);
        Assert.That(Objective(), Does.Contain("1 CHARGES"));
        Call(beacon, "HitShield");
        Assert.That(Objective(), Does.Contain("Shield down"));
        mission._Process(0.016);
        var status = blade.GetNode<Label>("BladeStatus");
        Assert.That(status.Text, Does.Contain("STRIKE THE EXPOSED BEACON"));
        Damage(beacon, 1000);
        Assert.That(Flag(blade, "Sealed"), Is.False);
        mission._Process(0.016);
        Assert.That(status.Text, Does.Contain("ACCESSIBLE"));
    }

    /// <summary>A rescue counts only when the civilians reach the shelter, and only once.</summary>
    [GdUnit4.TestCase]
    public void RescueCountsOnArrival()
    {
        Node mission = Mission(2);
        Node group = mission.GetNode("Actors/Rescue_residential");
        Assert.That(Text(group, "StatusText"), Does.Contain("3 LOCAL DEFENDERS"));
        Defeat(mission, "residential-route");
        Assert.That(Text(group, "StatusText"), Does.Contain("OCEANUS"));
        var fire = mission.GetNode<Node2D>("Actors/ResidentialRouteFire");
        Receive(fire, "douse", fire.Position + new Vector2(-180, -50));
        Tick(group, 0.1);
        Assert.That(Text(group, "StatusText"), Does.Contain("CIVILIANS MOVING"));
        Assert.That(Number(mission, "CivilianGroupsEvacuated"), Is.EqualTo(0));
        Fall(mission);
        Assert.That(Text(group, "StatusText"), Does.Contain("CIVILIANS MOVING"));
        Assert.That(Flag(fire, "PermanentlySafe"), Is.True);
        Tick(group, 5);
        Assert.That(Flag(group, "Evacuated"), Is.False);
        Tick(group, 1);
        Assert.That(Text(group, "StatusText"), Does.Contain("SHELTER REACHED"));
        Assert.That(Number(mission, "CivilianGroupsEvacuated"), Is.EqualTo(1));
        Tick(group, 10);
        Assert.That(Number(mission, "CivilianGroupsEvacuated"), Is.EqualTo(1));
        Assert.That(HasEvent(mission, "encounter:road-parry"), Is.False);
    }

    /// <summary>The last rescue names the barrier, then the battery, and the spire names its own defenders.</summary>
    [GdUnit4.TestCase]
    public void NextBlockerIsNamed()
    {
        Node mission = Mission(2);
        Node group = mission.GetNode("Actors/Rescue_extraction");
        Defeat(mission, "extraction-guard");
        Assert.That(Text(group, "StatusText"), Does.Contain("APEX TITAN"));
        var wall = mission.GetNode<Node2D>("Actors/MembraneRubble");
        Receive(wall, "slam", wall.Position + new Vector2(-120, -50));
        Assert.That(Text(group, "StatusText"), Does.Contain("BATTERY CORE"));
        Tick(mission);
        string spire = mission.GetNode<Label>("Actors/BiometricSpire1/DefenseStatus").Text;
        Assert.That(spire, Does.Contain("spire-street").And.Contain("4 LOCAL DEFENDERS"));
    }

    /// <summary>The recruited operatives clear the real fire and barrier.</summary>
    [GdUnit4.TestCase]
    public async Task RecruitedAbilitiesOpenTheRoute()
    {
        Node mission = Mission(2);
        await Frames();
        Node2D player = Player(mission);
        Call(mission.GetNode("Actors/OceanusJoins"), "Trigger");
        Call(player, "SwapOperative", "Oceanus");
        var fire = mission.GetNode<Node2D>("Actors/ResidentialRouteFire");
        Checkpoint(player, fire.Position + new Vector2(-180, -46));
        Ability(player);
        Assert.That(Flag(fire, "Cleared"), Is.True);
        Node group = mission.GetNode("Actors/Rescue_residential");
        Tick(group, 0.1);
        Assert.That(Flag(group, "RouteSecured"), Is.False);
        Defeat(mission, "residential-route");
        Tick(group, 0.1);
        Assert.That(Flag(group, "RouteSecured"), Is.True);
        Fall(mission);
        Assert.That(Flag(fire, "PermanentlySafe"), Is.True);
        Call(mission.GetNode("Actors/TitanJoins"), "Trigger");
        // Wait on simulation time: a wall-clock timer can outrun capped physics ticks.
        for (int frame = 0; frame < 120 && Number(player, "SwapCooldownTimer") > 0; frame++)
            await Physics();
        Assert.That(Number(player, "SwapCooldownTimer"), Is.EqualTo(0.0));
        Assert.That((bool)Call(player, "SwapOperative", "Apex Titan"), Is.True);
        var wall = mission.GetNode<Node2D>("Actors/TitanPracticeRubble");
        Checkpoint(player, wall.Position + new Vector2(-180, -46));
        // Cooldown is covered elsewhere; this checks the new operative's target.
        Zero(player, "AbilityCooldownTimer");
        Ability(player);
        Assert.That(Flag(wall, "Cleared"), Is.True);
    }

    /// <summary>A remote formation retires without completing, frees the budget and cannot be farmed.</summary>
    [GdUnit4.TestCase(2, "road-parry", "residential-entry")]
    [GdUnit4.TestCase(3, "s1-1", "s2-1")]
    public async Task RetirementCannotFarmRewards(int level, string first, string second)
    {
        Node mission = Mission(level);
        await Frames();
        Node2D player = Player(mission);
        Node encounter = mission.GetNode("Actors/Encounter_" + first);
        player.Position = new Vector2(800, 554);
        Call(encounter, "Activate");
        Damage(encounter.GetChild(0), 1000);
        double score = Points(mission);
        player.Position = new Vector2(8000, player.Position.Y);
        Tick(encounter);
        Assert.That(Flag(encounter, "Active"), Is.False);
        Assert.That(Flag(encounter, "Completed"), Is.False);
        Assert.That(Points(mission), Is.EqualTo(score));
        Assert.That((bool)Call(mission, "CanActivateEncounter", 4), Is.True);
        Node next = mission.GetNode("Actors/Encounter_" + second);
        Call(next, "Activate");
        Assert.That(Flag(next, "Active"), Is.True);
        await Frames();
        player.Position = new Vector2(800, 554);
        Call(next, "RetireIfRemote");
        Tick(encounter);
        Assert.That(Flag(encounter, "Active"), Is.True);
        Damage(encounter.GetChildren().First(enemy => !enemy.IsQueuedForDeletion()), 1000);
        Assert.That(Points(mission), Is.EqualTo(score));
    }

    /// <summary>Mission 3's shrines follow objective milestones even with every patrol unfought.</summary>
    [GdUnit4.TestCase]
    public async Task ShrinesFollowObjectiveMilestones()
    {
        Node mission = Mission(3);
        await Frames();
        Node2D player = Player(mission);
        Assert.That(mission.HasNode("PalaceGeometry/CombatSeal_s1-1"), Is.False);
        Assert.That(mission.HasNode("PalaceGeometry/HarmonicAccessInterlock"), Is.False);
        Assert.That(mission.HasNode("PalaceGeometry/CombatSeal_s7-1"), Is.True);
        Assert.That(mission.HasNode("PalaceGeometry/PracticeInterlock"), Is.True);
        string[] shrines = { "ShrineFreight", "ShrineRunoff", "ShrineHarmonic", "ShrineWest", "ShrineTower", "ShrineSummit", "ShrineEscape" };
        string[] events = { "barrier:insertion", "shipment:freight", "shipment:runoff", "lesson:aura", "uplink:west", "uplink:east", "lesson:mirage" };

        bool Visit(string name)
        {
            var shrine = mission.GetNode<Node2D>("Actors/" + name);
            player.Position = shrine.Position + new Vector2(0, -46);
            Tick(mission);
            return Flag(shrine, "Activated");
        }

        foreach (string name in shrines)
            Assert.That(Visit(name), Is.False, name);
        // Route order: each milestone is tested as soon as it is accepted.
        foreach (string id in new[]
        {
            "barrier:insertion", "encounter:s2-4", "shipment:freight", "encounter:s3-3", "shipment:runoff", "recruit:aura", "lesson:aura",
            "encounter:s5-4", "shipment:harmonic", "uplink:west", "encounter:s6-5", "uplink:east", "encounter:s7-1", "encounter:s7-2",
            "coupler:west", "encounter:s7-3", "coupler:east", "encounter:s7-4", "encounter:s7-5", "relay:central", "recruit:mirage", "lesson:mirage",
        })
        {
            Seed(mission, id);
            int index = System.Array.IndexOf(events, id);
            if (index >= 0)
                Assert.That(Visit(shrines[index]), Is.True, id);
        }
        Assert.That(Flag(mission, "ExtractionReady"), Is.True);
        Assert.That(HasEvent(mission, "encounter:s8-4"), Is.False);
        Tick(mission);
        Assert.That(Text(mission, "CurrentObjective"), Does.Contain("Patrol combat is optional"));
    }
}
