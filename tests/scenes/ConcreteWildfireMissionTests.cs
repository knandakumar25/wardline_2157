using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Each mission's build steps run on bare world and actor nodes, without entering the tree.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class ConcreteWildfireMissionTests
{
    /// <summary>Frees the missions.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    private static T Bare<T>(params string[] steps) where T : CodeLevel, new()
    {
        var mission = Own(new T());
        var world = new Node2D();
        var actors = new Node2D();
        mission.AddChild(world);
        mission.AddChild(actors);
        Set(mission, "World", world);
        Set(mission, "Actors", actors);
        foreach (string step in steps) Call(mission, step);
        return mission;
    }

    private static Node Actors(CodeLevel mission) => Get<Node2D>(mission, "Actors");

    private static System.Collections.ICollection List(object mission, string name) => Get<System.Collections.ICollection>(mission, name);

    private static int Manual(object mission) => List(mission, "_encounters").Cast<WildfireEncounter>().Count(e => e.ManualActivation);

    private static string Music(int mission) => $"res://assets/music/wardline/mission-{mission:00}.ogg";

    private static int Number(CodeLevel mission) => Get<int>(mission, "MissionNumber");

    private static string Objective(CodeLevel mission) => (string)Call(mission, "ComputeObjective");

    /// <summary>Mission 2's gates, spires, rescues, encounters, battery and artillery.</summary>
    [GdUnit4.TestCase]
    public void WildfireParts()
    {
        var mission = Bare<ConcreteWildfireMission>("BuildGeometry", "BuildObjectives", "SpawnEnemies", "BuildHazards");
        var children = Actors(mission).GetChildren();
        Assert.That(children.Count(c => c is AbilityGate), Is.EqualTo(9));
        Assert.That(children.Count(c => c is PalaceObjective objective && objective.Kind == "Beacon"), Is.EqualTo(3));
        Assert.That(children.Count(c => c is WildfireRescueGroup), Is.EqualTo(3));
        Assert.That(children.Count(c => c is WildfireEncounter), Is.EqualTo(20));
        Assert.That(mission.Battery, Is.Not.Null);
        Assert.That(mission.Artillery.Lanes.Length, Is.EqualTo(6));
        Assert.That(mission.Battery.Reinforcements.ManualActivation, Is.True);
        Assert.That((mission.MusicPath, Number(mission)), Is.EqualTo((Music(2), 2)));
    }

    /// <summary>The membrane opens after all three spires, and extraction stays shut.</summary>
    [GdUnit4.TestCase]
    public void WildfireLedgerRules()
    {
        var mission = Bare<ConcreteWildfireMission>();
        Assert.That(mission.MembraneOpen || mission.ExtractionReady, Is.False);
        foreach (string id in new[] { "street", "tower", "courtyard" })
        {
            mission.Progress.Complete("encounter:spire-" + id);
            mission.Progress.Complete("spire:" + id);
        }
        Assert.That((mission.MembraneOpen, mission.SpiresDisabled), Is.EqualTo((true, 3)));
        Assert.That(mission.HasCombatEvent("encounter:x"), Is.False);
        Assert.That(mission.CanActivateEncounter(4), Is.True);
    }

    /// <summary>Mission 1's landmarks, shrines and fragments.</summary>
    [GdUnit4.TestCase]
    public void PalaceParts()
    {
        var mission = Bare<PalaceMission>("BuildGeometry");
        Assert.That(Get<System.Collections.IEnumerable>(mission, "FragmentPositions").Cast<object>().Count(), Is.EqualTo(3));
        Assert.That(Get<System.Collections.IEnumerable>(mission, "Shrines").Cast<object>().Count(), Is.EqualTo(3));
        var names = Get<Node2D>(mission, "World").GetChildren().Select(c => c.Name.ToString()).ToList();
        foreach (string expected in new[] { "DojoGate", "GorgeLedge6", "ArchiveShelf4", "BeaconDais", "SkyFerry", "EastWall" })
            Assert.That(names, Does.Contain(expected));
        Assert.That(mission.MusicPath, Is.EqualTo(Music(1)));
        Assert.That((string)Call(mission, "FragmentLog", 3), Does.Contain("Data-Blade"));
    }

    /// <summary>Mission 4's floor, seals, encounters and crowd limit.</summary>
    [GdUnit4.TestCase]
    public void AegisParts()
    {
        foreach (var (x, floor) in new[] { (100f, 600f), (12000f, 500f), (16000f, 0f), (17000f, 100f), (21000f, 600f) })
            Assert.That(ShatteredAegisMission.RouteFloor(x), Is.EqualTo(floor), $"{x}");
        var mission = Bare<ShatteredAegisMission>("BuildGeometry", "SpawnEnemies");
        Assert.That((List(mission, "_seals").Count, List(mission, "_encounters").Count), Is.EqualTo((7, 14)));
        Assert.That((mission.CanActivateEncounter(4), mission.CanActivateEncounter(5)), Is.EqualTo((true, false)));
        Assert.That(mission.MusicPath, Is.EqualTo(Music(4)));
        Assert.That(mission.BossDefeated, Is.False);
    }

    /// <summary>Mission 5's formations, seals, terminals and enemy floor.</summary>
    [GdUnit4.TestCase]
    public void NamesParts()
    {
        var mission = Bare<NamesWithoutNumbersMission>("BuildGeometry", "BuildObjectives", "BuildHazards", "SpawnEnemies");
        Assert.That(List(mission, "_encounters").Count, Is.EqualTo(17));
        foreach (WildfireEncounter encounter in List(mission, "_encounters"))
            Assert.That(encounter.Members.Length, Is.EqualTo(3));
        Assert.That((List(mission, "_seals").Count, List(mission, "_terminals").Count), Is.EqualTo((8, 6)));
        foreach (var (x, floor) in new[] { (100f, 600f), (2250f, 520f), (2450f, 500f) })
            Assert.That((float)Call(typeof(NamesWithoutNumbersMission), "EnemyFloor", x), Is.EqualTo(floor), $"{x}");
        Assert.That(mission.MusicPath, Is.EqualTo(Music(5)));
        Assert.That(Objective(mission), Does.Contain("service defenders"));
    }

    /// <summary>Mission 3's floor, encounters, targets and seals.</summary>
    [GdUnit4.TestCase]
    public void NeonRustParts()
    {
        foreach (var (x, floor) in new[] { (100f, 600f), (29000f, 500f), (36000f, -500f), (50000f, 600f) })
            Assert.That(NeonRustMission.RouteFloor(x), Is.EqualTo(floor), $"{x}");
        var mission = Bare<NeonRustMission>("BuildGeometry", "BuildObjectives", "SpawnEnemies");
        Assert.That((List(mission, "_encounters").Count, List(mission, "_targets").Count), Is.EqualTo((30, 10)));
        // Two objective interlocks and nine combat seals.
        Assert.That(List(mission, "_seals").Count, Is.EqualTo(11));
        Assert.That(mission.MusicPath, Is.EqualTo(Music(3)));
    }

    /// <summary>Missions 6 and 7 have their encounters, three of them woken by objectives.</summary>
    [GdUnit4.TestCase]
    public void CyberGraveAndFoundryParts()
    {
        var grave = Bare<CyberGraveMission>("BuildGeometry", "SpawnEnemies");
        Assert.That((List(grave, "_encounters").Count, Manual(grave)), Is.EqualTo((15, 3)));
        Assert.That(grave.MusicPath, Is.EqualTo(Music(6)));
        Assert.That(Objective(grave), Is.Not.Empty);
        var foundry = Bare<FoundryForgeMission>("BuildGeometry", "SpawnEnemies");
        Assert.That((List(foundry, "_encounters").Count, Manual(foundry)), Is.EqualTo((14, 3)));
        Assert.That(foundry.MusicPath, Is.EqualTo(Music(7)));
        Assert.That(Objective(foundry), Is.Not.Empty);
    }

    private static void Finale<T>(int number) where T : CodeLevel, new()
    {
        var mission = Bare<T>("BuildGeometry", "SpawnEnemies");
        var encounters = Actors(mission).GetChildren().OfType<WildfireEncounter>().ToList();
        Assert.That((encounters.Count, encounters.Count(e => e.ManualActivation)), Is.EqualTo((14, 3)), typeof(T).Name);
        Assert.That((Number(mission), mission.MusicPath), Is.EqualTo((number, Music(number))));
        Assert.That(Objective(mission), Is.Not.Empty);
    }

    /// <summary>Missions 8 to 12 share their shape.</summary>
    [GdUnit4.TestCase]
    public void FinaleMissions()
    {
        Finale<StratosDocksMission>(8);
        Finale<SpireOuterHullMission>(9);
        Finale<CyberNexusMission>(10);
        Finale<ApexBastionMission>(11);
        Finale<JudgmentDayMission>(12);
    }

    /// <summary>The top-down mission's walls and speaker lines.</summary>
    [GdUnit4.TestCase]
    public void IsometricWallsAndLines()
    {
        var mission = Own(new IsometricMission());
        var root = new Node2D();
        mission.AddChild(root);
        Set(mission, "_collisionRoot", root);
        Call(mission, "BuildWorldBounds");
        Call(mission, "BuildCoverCollisions");
        Assert.That(root.GetChildCount(), Is.EqualTo(17));
        Assert.That((string)Call(typeof(IsometricMission), "DialogueFor", "Surya Prime"), Does.StartWith("SURYA:"));
        Assert.That((string)Call(typeof(IsometricMission), "DialogueFor", "unknown"), Does.StartWith("AXIOM-7:"));
    }
}
