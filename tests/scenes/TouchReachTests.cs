using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>A screen touch sent through the engine reaches the on-screen buttons of a 3D mission.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class TouchReachTests
{
    /// <summary>The hidden pause menu once covered the screen and swallowed every touch.</summary>
    [GdUnit4.TestCase]
    public async Task TouchHoldsTheAttackButton()
    {
        var mission = GD.Load<PackedScene>("res://scenes/prototype3d/mission1.tscn").Instantiate<GridlockMission>();
        Root.AddChild(mission);
        await Frames(3);
        mission.Touch.SetWanted(true);
        await Frames(3);
        var button = mission.Touch.FindChildren("Touch_world_attack", "", true, false).Cast<TouchActionButton>().Single();
        Vector2 at = Root.GetViewport().GetFinalTransform() * button.GetGlobalRect().GetCenter();
        Input.ParseInputEvent(new InputEventScreenTouch { Index = 0, Position = at, Pressed = true });
        Input.FlushBufferedEvents();
        await Frames(2);
        bool held = button.IsHeld, pressed = Input.IsActionPressed("world_attack");
        Input.ParseInputEvent(new InputEventScreenTouch { Index = 0, Position = at, Pressed = false });
        Input.FlushBufferedEvents();
        await Frames(2);
        mission.Free();
        Assert.That(held && pressed, Is.True, "touch reached the button");
        Assert.That(Input.IsActionPressed("world_attack"), Is.False);
    }

    /// <summary>Waits for drawn frames.</summary>
    private static async Task Frames(int count)
    {
        for (int i = 0; i < count; i++)
            await Root.ToSignal((SceneTree)Engine.GetMainLoop(), SceneTree.SignalName.ProcessFrame);
    }
}
