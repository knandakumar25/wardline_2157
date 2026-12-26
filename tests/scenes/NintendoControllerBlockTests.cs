using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// Nintendo pads must do nothing. No controller is needed: the tests reject a device number directly and
/// feed events for it. Real hardware detection is not covered.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public partial class NintendoControllerBlockTests
{
    /// <summary>Counts controller presses that reach an ordinary node.</summary>
    private partial class Probe : Node
    {
        /// <summary>Device numbers seen, in order.</summary>
        public readonly System.Collections.Generic.List<int> Seen = new();

        /// <summary>Records each controller button event.</summary>
        public override void _Input(InputEvent @event)
        {
            if (@event is InputEventJoypadButton)
                Seen.Add(@event.Device);
        }
    }

    /// <summary>Accepts every pad again.</summary>
    [GdUnit4.AfterTest]
    public void Clear() => NintendoControllerBlock.Reject(System.Array.Empty<int>());

    [GdUnit4.TestCase("Nintendo Switch Pro Controller", 0x057E, true)]
    [GdUnit4.TestCase("Pro Controller", 0x057E, true)]
    [GdUnit4.TestCase("Joy-Con (L)", 0, true)]
    [GdUnit4.TestCase("PowerA Wired Controller for Switch", 0x20D6, true)]
    [GdUnit4.TestCase("Xbox Wireless Controller", 0x045E, false)]
    [GdUnit4.TestCase("DualSense Wireless Controller", 0x054C, false)]
    [GdUnit4.TestCase("Generic USB Joystick", 0, false)]
    /// <summary>The vendor ID or a Switch name marks a pad; Xbox, PlayStation and unknown pads stay.</summary>
    public void RecognizesNintendoPads(string name, int vendor, bool expected) =>
        Assert.That(NintendoControllerBlock.IsNintendo(name, vendor), Is.EqualTo(expected));

    /// <summary>A rejected device matches no action; others still do, and bindings are restored afterwards.</summary>
    [GdUnit4.TestCase]
    public void RejectedDeviceMatchesNoAction()
    {
        InputActionDefaults.Initialize();
        var actions = InputMap.GetActions().ToArray();
        int[] before = actions.Select(action => InputMap.ActionGetEvents(action).Count).ToArray();

        NintendoControllerBlock.Reject(new[] { 1 });
        foreach (StringName action in actions)
            foreach (InputEvent binding in InputMap.ActionGetEvents(action).Where(e => e is InputEventJoypadButton or InputEventJoypadMotion))
                Assert.That(binding.Device, Is.Not.EqualTo(1).And.Not.EqualTo(-1), action.ToString());
        Assert.That(InputMap.EventIsAction(Press(1), "jump"), Is.False);
        Assert.That(InputMap.EventIsAction(Press(0), "jump"), Is.True);

        NintendoControllerBlock.Reject(System.Array.Empty<int>());
        Assert.That(InputMap.EventIsAction(Press(1), "jump"), Is.True);
        Assert.That(actions.Select(action => InputMap.ActionGetEvents(action).Count), Is.EqualTo(before));
    }

    /// <summary>Screens never receive a rejected pad's raw events, even nodes added after the guard.</summary>
    [GdUnit4.TestCase]
    public async Task RawEventsAreSwallowed()
    {
        var probe = new Probe();
        Root.AddChild(probe);
        try
        {
            var tree = (SceneTree)Engine.GetMainLoop();
            for (int i = 0; i < 3; i++)
                await Root.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            NintendoControllerBlock.Reject(new[] { 1 });
            Root.PushInput(Press(1));
            Root.PushInput(Press(0));
            Assert.That(probe.Seen, Is.EqualTo(new[] { 0 }));
        }
        finally
        {
            probe.Free();
        }
    }

    /// <summary>A south-button press from one device.</summary>
    private static InputEventJoypadButton Press(int device) =>
        new() { ButtonIndex = JoyButton.A, Pressed = true, Device = device };
}
