using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.MissionActions;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// Structure of the twelve missions: they load, the squad matches the story, every objective stands on a
/// platform reachable with conservative jump limits, gate walls reach the floor and gates need their operative.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class CampaignLayoutTests
{
    private const int GateSurface = 4;

    // The weakest jump (Apex Titan) clears about 177 px up and 256 px across at run speed.
    private const float MaxUp = 160, MaxGapLevel = 200, MaxGapDrop = 260;

    /// <summary>A platform's span and top; movers span their whole travel.</summary>
    private sealed record Surface(float Left, float Right, float Top);

    /// <summary>Frees missions.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Cleanup();
        CampaignProgress.PrepareMission(1);
    }

    private static string Path(int level) => $"res://scenes/gameplay/level{level}.tscn";

    /// <summary>A mission with its arrival skipped.</summary>
    private static Node Mission(int level)
    {
        CampaignProgress.PrepareMission(level);
        Node mission = Load(Path(level));
        string intro = level switch { 2 => "ConcreteWildfireIntro", 3 => "NeonRustIntro", 4 => "ShatteredAegisIntro", _ => null };
        if (intro != null)
            Call(mission.GetNode(intro), "Finish");
        return mission;
    }

    private static bool IsGate(Node node)
    {
        Variant surface = node.Get("Surface");
        return surface.VariantType != Variant.Type.Nil && surface.AsInt32() == GateSurface;
    }

    /// <summary>Everything that can be stood on. Gates are doors; tall wall tops simply never become reachable.</summary>
    private static List<Surface> Surfaces(Node mission)
    {
        var surfaces = new List<Surface>();
        foreach (Node2D node in mission.GetNode("PalaceGeometry").GetChildren().OfType<Node2D>())
        {
            Variant size = node.Get("Size");
            if (node.Name == "WorldCeiling" || size.VariantType == Variant.Type.Nil || IsGate(node))
                continue;
            Variant travel = node.Get("Travel");
            float extra = travel.VariantType == Variant.Type.Nil ? 0 : Math.Max(travel.AsVector2().X, 0);
            surfaces.Add(new Surface(node.Position.X, node.Position.X + size.AsVector2().X + extra, node.Position.Y));
        }
        return surfaces;
    }

    private static bool CanJump(Surface from, Surface to)
    {
        float gap = Math.Max(0, Math.Max(to.Left - from.Right, from.Left - to.Right));
        float up = from.Top - to.Top;
        if (up > MaxUp)
            return false;
        if (up > 100)
            return gap <= 120;
        return gap <= (up >= -40 ? MaxGapLevel : MaxGapDrop);
    }

    private static List<Surface> Reachable(List<Surface> surfaces, Vector2 start)
    {
        var seen = surfaces.Where(s => start.X >= s.Left && start.X <= s.Right && Math.Abs(start.Y - s.Top) < 8).ToList();
        for (int next = 0; next < seen.Count; next++)
            seen.AddRange(surfaces.Where(to => !seen.Contains(to) && CanJump(seen[next], to)).ToList());
        return seen;
    }

    /// <summary>Every mission has a player, HUD, pause menu and ceiling.</summary>
    [GdUnit4.TestCase]
    public void AllMissionsLoad()
    {
        for (int level = 1; level <= 12; level++)
        {
            Node mission = Mission(level);
            foreach (string node in new[] { "Actors/CyberShogun", "CyberCombatHud", "CanvasLayer/PauseMenu", "PalaceGeometry/WorldCeiling" })
                Assert.That(mission.GetNodeOrNull(node), Is.Not.Null, $"Level {level}: {node}");
            Cleanup();
        }
    }

    /// <summary>The squad at each start follows the story.</summary>
    [GdUnit4.TestCase(1, 1)]
    [GdUnit4.TestCase(2, 1)]
    [GdUnit4.TestCase(3, 3)]
    [GdUnit4.TestCase(4, 5)]
    public void SquadFollowsTheStory(int level, int expected)
    {
        Mission(level);
        Assert.That(OperativeRoster.Current.Unlocked().Count, Is.EqualTo(expected));
    }

    /// <summary>Shrines, fragments, exits and targets are reachable.</summary>
    [GdUnit4.TestCase]
    public void ObjectivesAreReachable()
    {
        for (int level = 1; level <= 12; level++)
        {
            Node mission = Mission(level);
            var surfaces = Surfaces(mission);
            var reachable = Reachable(surfaces, mission.GetNode<Node2D>("Actors/CyberShogun").Position + new Vector2(0, 46));
            Assert.That(reachable, Is.Not.Empty, $"Level {level}");
            foreach (Node2D node in mission.GetNode("Actors").GetChildren().OfType<Node2D>())
            {
                string name = node.Name.ToString();
                if (!(name.StartsWith("Shrine") || name.StartsWith("MemoryFragment") || name.StartsWith("BiometricSpire")
                    || name is "ExtractionGate" or "DataBlade" or "DemolitionBeacon"))
                    continue;
                Vector2 at = node.Position;
                Assert.That(reachable.Any(s => at.X >= s.Left - 4 && at.X <= s.Right + 4 && Math.Abs(at.Y - s.Top) < 8), Is.True,
                    $"Level {level}: {name} at {at} is not on a reachable platform");
            }
            Cleanup();
        }
    }

    /// <summary>A gate that stops short of the ground could be walked under.</summary>
    [GdUnit4.TestCase]
    public void GateWallsReachTheFloor()
    {
        for (int level = 1; level <= 12; level++)
        {
            Node mission = Mission(level);
            var surfaces = Surfaces(mission);
            foreach (Node2D gate in mission.GetNode("PalaceGeometry").GetChildren().OfType<Node2D>().Where(IsGate))
            {
                Vector2 size = gate.Get("Size").AsVector2();
                float x = gate.Position.X + size.X * 0.5f, bottom = gate.Position.Y + size.Y;
                Assert.That(surfaces.Any(s => x >= s.Left - 1 && x <= s.Right + 1 && Math.Abs(s.Top - bottom) < 8), Is.True,
                    $"Level {level}: gate {gate.Name} bottom {bottom} does not meet a floor");
            }
            Cleanup();
        }
    }

    /// <summary>Mission 2's fire needs Oceanus and its rubble needs Titan.</summary>
    [GdUnit4.TestCase]
    public void FireAndRubbleNeedTheirOperatives()
    {
        Node mission = Mission(2);
        var fire = mission.GetNode<Node2D>("Actors/FireCorridor1");
        var rubble = mission.GetNode<Node2D>("Actors/MembraneRubble");
        OperativeRoster.Current.Unlock("Oceanus");
        OperativeRoster.Current.Unlock("Apex Titan");
        var offset = new Vector2(-100, -50);
        Assert.That(Receive(fire, "slam", fire.GlobalPosition + offset), Is.False);
        Assert.That(Receive(fire, "douse", fire.GlobalPosition + offset), Is.True);
        Assert.That(Receive(rubble, "douse", rubble.GlobalPosition + offset), Is.False);
        Assert.That(Receive(rubble, "slam", rubble.GlobalPosition + offset), Is.True);
    }

    /// <summary>The membrane opens only after all three spires, each behind its own defenders.</summary>
    [GdUnit4.TestCase]
    public async Task MembraneNeedsThreeSpires()
    {
        Node mission = Mission(2);
        Node membrane = mission.GetNode("PalaceGeometry/Membrane");
        foreach (string id in new[] { "street", "tower", "courtyard" })
        {
            Node encounter = mission.GetNode("Actors/Encounter_spire-" + id);
            Call(encounter, "Activate");
            foreach (Node enemy in encounter.GetChildren())
                Damage(enemy, 1000);
        }
        // Shields drop in the mission's physics step, which runs after the first awaited frame resumes.
        await Physics(2);
        for (int index = 1; index <= 3; index++)
        {
            Assert.That(Flag(membrane, "IsOpen"), Is.False);
            Damage(mission.GetNode("Actors/BiometricSpire" + index), 1000);
        }
        Assert.That(Flag(membrane, "IsOpen"), Is.True);
        Assert.That(Number(mission, "SpiresDisabled"), Is.EqualTo(3));
    }

    /// <summary>Mission 3's relay rejects abilities until every sabotage step, then takes Phoenicia's only.</summary>
    [GdUnit4.TestCase]
    public async Task RelayNeedsEverySabotageStep()
    {
        Node mission = Mission(3);
        await Frames();
        var relay = mission.GetNode<Node2D>("Actors/CommRelay");
        Assert.That(Receive(relay, "slam", relay.GlobalPosition), Is.False);
        Assert.That(Receive(relay, "resonate", relay.GlobalPosition), Is.False);
        Assert.That(Flag(mission, "CommsBlackedOut"), Is.False);
        int[] groups = { 3, 4, 3, 2, 4, 5, 5 };
        for (int section = 1; section <= groups.Length; section++)
            for (int group = 1; group <= groups[section - 1]; group++)
                Seed(mission, $"encounter:s{section}-{group}");
        Seed(mission, "shipment:freight", "shipment:runoff", "recruit:aura", "lesson:aura", "shipment:harmonic",
            "uplink:west", "uplink:east", "coupler:west", "coupler:east", "encounter:s7-4", "encounter:s7-5");
        Assert.That(Receive(relay, "resonate", relay.GlobalPosition + new Vector2(-150, 0)), Is.True);
        Assert.That(Flag(mission, "CommsBlackedOut"), Is.True);
    }

    /// <summary>Missions 3 and 4 each have a lethal laser curtain.</summary>
    [GdUnit4.TestCase(3)]
    [GdUnit4.TestCase(4)]
    public void LethalCurtains(int level)
    {
        Node mission = Mission(level);
        Assert.That(mission.GetNode("Actors").GetChildren().OfType<CyberLaserGrid2D>()
            .Any(laser => Flag(laser, "AlwaysActive") && Number(laser, "Damage") >= 999), Is.True);
        Assert.That(Flag(mission.GetNode("Actors/CyberShogun"), "IsPhased"), Is.False);
    }

    /// <summary>Walking to Mission 4's arena without the objectives spawns nothing and opens nothing.</summary>
    [GdUnit4.TestCase]
    public void ArenaRequiresObjectives()
    {
        Node mission = Mission(4);
        mission.GetNode<Node2D>("Actors/CyberShogun").Position = new Vector2(22000, 554);
        Tick(mission);
        Assert.That(Get<object>(mission, "Boss"), Is.Null);
        Assert.That(Flag(mission.GetNode("PalaceGeometry/BorderWall"), "IsOpen"), Is.False);
        Assert.That(Flag(mission, "BossDefeated"), Is.False);
    }

    /// <summary>The catalog names the twelve scenes in order; Missions 1 to 3 open their 3D versions.</summary>
    [GdUnit4.TestCase]
    public void CatalogNamesTheTwelveScenes()
    {
        for (int level = 1; level <= 12; level++)
            Assert.That(LevelCatalog.ScenePath(level), Is.EqualTo(level <= 3 ? $"res://scenes/prototype3d/mission{level}.tscn" : Path(level)));
        Assert.That(LevelCatalog.Count, Is.EqualTo(12));
    }
}
