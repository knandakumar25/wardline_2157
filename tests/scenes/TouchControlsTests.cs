using System.Linq;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The live touch controls: buttons and the stick press real InputMap actions, several fingers work at once,
/// hiding releases everything, and touches and keys decide whether they show. No touchscreen is needed.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class TouchControlsTests
{
    /// <summary>Frees the controls and applies their releases.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Cleanup();
        Input.FlushBufferedEvents();
    }

    /// <summary>A controls layer with one layout, shown unless a test wants the startup state.</summary>
    private static TouchControls Controls(string layout, bool wanted = true)
    {
        var controls = new TouchControls();
        controls.UseLayout(layout);
        Add(controls);
        if (wanted)
            controls.SetWanted(true);
        return controls;
    }

    private static InputEventScreenTouch Touch(int index, bool pressed) => new() { Index = index, Pressed = pressed };

    private static InputEventMouseButton Click(int device = 0) =>
        new() { ButtonIndex = MouseButton.Left, Pressed = true, Device = device };

    /// <summary>Whether an action is held, after applying buffered input.</summary>
    private static bool Held(string action)
    {
        Input.FlushBufferedEvents();
        return Input.IsActionPressed(action);
    }

    private static float Strength(string action)
    {
        Input.FlushBufferedEvents();
        return Input.GetActionStrength(action);
    }

    private static void Move(Control stick, float x, float y) => stick.EmitSignal("moved", new Vector2(x, y));

    /// <summary>A button holds its action until its finger lifts.</summary>
    [GdUnit4.TestCase]
    public void ButtonHoldsItsAction()
    {
        var jump = Controls("platformer").ButtonFor("jump");
        jump._GuiInput(Touch(0, true));
        Assert.That(Held("jump"), Is.True);
        jump._GuiInput(Touch(0, false));
        Assert.That(Held("jump"), Is.False);
    }

    /// <summary>Two fingers hold two actions, another finger's lift is ignored, and freeing releases both.</summary>
    [GdUnit4.TestCase]
    public void TwoFingersHoldTwoActions()
    {
        var controls = Controls("platformer");
        var jump = controls.ButtonFor("jump");
        jump._GuiInput(Touch(0, true));
        controls.ButtonFor("attack")._GuiInput(Touch(1, true));
        Assert.That(Held("jump"), Is.True);
        Assert.That(Held("attack"), Is.True);
        jump._GuiInput(Touch(1, false));
        Assert.That(Held("jump"), Is.True);
        Cleanup();
        Assert.That(Held("jump"), Is.False);
        Assert.That(Held("attack"), Is.False);
    }

    /// <summary>The stick sets strength, and letting go clears it.</summary>
    [GdUnit4.TestCase]
    public void JoystickStrength()
    {
        Control stick = Controls("world").Joystick;
        Assert.That(stick, Is.Not.Null);
        Move(stick, -0.8f, 0);
        Assert.That(Strength("world_left"), Is.EqualTo(0.8f).Within(0.01f));
        Assert.That(Strength("world_right"), Is.EqualTo(0f));
        Move(stick, 0, 0);
        Assert.That(Strength("world_left"), Is.EqualTo(0f));
    }

    /// <summary>Pushing up in the platformer does not jump.</summary>
    [GdUnit4.TestCase]
    public void PlatformerStickUpNeverJumps()
    {
        Control stick = Controls("platformer").Joystick;
        Move(stick, 0, -1);
        Assert.That(Held("jump"), Is.False);
        Move(stick, 0, 0);
    }

    /// <summary>Suppressing the controls releases held actions.</summary>
    [GdUnit4.TestCase]
    public void HidingReleasesHeldActions()
    {
        var controls = Controls("isometric");
        controls.ButtonFor("iso_dash")._GuiInput(Touch(0, true));
        Move(controls.Joystick, 0, 1);
        Assert.That(Held("iso_dash"), Is.True);
        Assert.That(Held("iso_move_down"), Is.True);
        controls.SetSuppressed(true);
        Assert.That(controls.IsShown, Is.False);
        Assert.That(Held("iso_dash"), Is.False);
        Assert.That(Held("iso_move_down"), Is.False);
    }

    /// <summary>A touch shows, its copied mouse click keeps them, and a key or real click hides them.</summary>
    [GdUnit4.TestCase]
    public void TouchShowsAndRealInputHides()
    {
        var controls = Controls("platformer", wanted: false);
        // Desktop and headless builds start hidden.
        Assert.That(controls.IsShown, Is.False);
        controls._Input(Touch(0, true));
        Assert.That(controls.IsShown, Is.True);
        controls._Input(Click((int)InputEvent.DeviceIdEmulation));
        Assert.That(controls.IsShown, Is.True);
        controls._Input(new InputEventKey { PhysicalKeycode = Key.A, Pressed = true });
        Assert.That(controls.IsShown, Is.False);
        controls._Input(Touch(0, true));
        controls._Input(Click());
        Assert.That(controls.IsShown, Is.False);
    }

    /// <summary>The squad button can be hidden and shown.</summary>
    [GdUnit4.TestCase]
    public void SquadButtonToggles()
    {
        var controls = Controls("platformer");
        var squad = controls.ButtonFor("squad_next");
        controls.SetButtonVisible("squad_next", false);
        Assert.That(squad.Visible, Is.False);
        controls.SetButtonVisible("squad_next", true);
        Assert.That(squad.Visible, Is.True);
    }

    /// <summary>Buttons are circles inside the view that do not overlap.</summary>
    [GdUnit4.TestCase("platformer")]
    [GdUnit4.TestCase("isometric")]
    [GdUnit4.TestCase("world")]
    public void ButtonsStayInsideWithoutOverlap(string layout)
    {
        var controls = Controls(layout);
        var view = new Rect2(Vector2.Zero, SceneTest.Root.GetVisibleRect().Size);
        var rects = controls.GetNode("Root").GetChildren().OfType<Control>()
            .Where(child => child.Name.ToString().StartsWith("Touch_") && child.Visible)
            .Select(child => new Rect2(child.Position, child.Size)).ToList();
        Assert.That(rects, Is.Not.Empty);
        for (int i = 0; i < rects.Count; i++)
        {
            Assert.That(view.Encloses(rects[i]), Is.True, $"{layout} {rects[i]}");
            for (int j = 0; j < i; j++)
                Assert.That(rects[i].GetCenter().DistanceTo(rects[j].GetCenter()),
                    Is.GreaterThanOrEqualTo((rects[i].Size.X + rects[j].Size.X) * 0.5f), $"{layout} {rects[i]} vs {rects[j]}");
        }
    }

    /// <summary>In a mission, a tap followed by its copied click keeps the touch hint.</summary>
    [GdUnit4.TestCase]
    public void MissionTapKeepsTheTouchHint()
    {
        var mission = Load<CodeLevel>("res://scenes/gameplay/level1.tscn");
        TouchControls controls = mission.TouchControlsNode;
        Assert.That(controls, Is.Not.Null);
        mission._Input(Touch(0, true));
        controls._Input(Touch(0, true));
        var copied = Click((int)InputEvent.DeviceIdEmulation);
        mission._Input(copied);
        controls._Input(copied);
        Assert.That(mission.ControlsHintText, Does.Contain("touch"));
        Assert.That(controls.IsShown, Is.True);
        controls.SetWanted(false);
    }

    /// <summary>A thumb left on a hidden stick presses nothing, and the stick lets go of that finger.</summary>
    [GdUnit4.TestCase]
    public void HiddenControlsIgnoreAHeldThumb()
    {
        var controls = Controls("world");
        Control stick = controls.Joystick;
        stick.Call("_begin", new Vector2(40, 40));
        Assert.That(stick.Call("is_active").AsBool(), Is.True);
        controls.SetSuppressed(true);
        Assert.That(stick.Call("is_active").AsBool(), Is.False);
        Move(stick, 1, 0);
        Assert.That(Held("world_right"), Is.False);
        controls.SetSuppressed(false);
        Move(stick, 1, 0);
        Assert.That(Held("world_right"), Is.True);
        Cleanup();
        Assert.That(Held("world_right"), Is.False);
    }

    /// <summary>Losing focus releases everything, and the next touch works.</summary>
    [GdUnit4.TestCase]
    public void FocusLossReleasesEverything()
    {
        var controls = Controls("platformer");
        var jump = controls.ButtonFor("jump");
        jump._GuiInput(Touch(0, true));
        Assert.That(Held("jump"), Is.True);
        controls.Notification((int)Node.NotificationApplicationFocusOut);
        Assert.That(Held("jump"), Is.False);
        jump._GuiInput(Touch(2, true));
        Assert.That(Held("jump"), Is.True);
    }

    /// <summary>The isometric pause panel has a Resume button that unpauses.</summary>
    [GdUnit4.TestCase]
    public void IsometricPauseHasResume()
    {
        var mission = Add(new IsometricMission());
        mission._Input(new InputEventAction { Action = "iso_pause", Pressed = true });
        Assert.That(mission.IsPaused, Is.True);
        var resume = (Button)mission.FindChild("ResumeButton", true, false);
        Assert.That(resume, Is.Not.Null);
        Assert.That(resume.IsVisibleInTree(), Is.True);
        resume.EmitSignal(BaseButton.SignalName.Pressed);
        Assert.That(mission.IsPaused, Is.False);
        Assert.That(SceneTest.Tree.Paused, Is.False);
    }
}
