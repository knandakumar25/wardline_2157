using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The 3D street prototype loads, a swing damages the robot and a dodge moves the hero. Not a play test.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class StreetPrototypeTests
{
    private StreetPrototype _street;

    /// <summary>Loads a fresh street.</summary>
    [GdUnit4.BeforeTest]
    public async Task Load()
    {
        _street = GD.Load<PackedScene>("res://scenes/prototype3d/street.tscn").Instantiate<StreetPrototype>();
        Root.AddChild(_street);
        await Frames(2);
    }

    /// <summary>Removes the street.</summary>
    [GdUnit4.AfterTest]
    public void Unload() => _street.Free();

    /// <summary>Three swings in reach knock the robot down; one from far away does nothing.</summary>
    [GdUnit4.TestCase]
    public async Task SwingsDamageTheRobotOnlyInReach()
    {
        _street.Hero.Attack();
        await Frames(40);
        Assert.That(_street.Robot.Health, Is.EqualTo(PracticeRobot.MaxHealth), "too far away");

        _street.Hero.Position = _street.Robot.Position + new Vector3(-1.4f, 0, 0);
        for (int swing = 0; swing < PracticeRobot.MaxHealth; swing++)
        {
            _street.Hero.Attack();
            await Frames(40);
        }
        Assert.That(_street.Robot.Alive, Is.False);
    }

    /// <summary>A dodge carries the hero along the held direction and then ends.</summary>
    [GdUnit4.TestCase]
    public async Task DodgeMovesTheHero()
    {
        float start = _street.Hero.Position.X;
        _street.Hero.Dodge(Vector3.Left);
        await Frames(40);
        Assert.That(_street.Hero.Position.X, Is.LessThan(start - 2.0f));
        Assert.That(_street.Hero.Dodging, Is.False);
    }

    /// <summary>Waits for a number of physics frames.</summary>
    private static async Task Frames(int count)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        for (int i = 0; i < count; i++)
            await Root.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
    }
}
