using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Makes Nintendo controllers do nothing (owner, 2026-12-26: Switch is not supported). Two things are
/// needed: every controller binding in the InputMap is limited to the other device numbers, so action
/// polling never sees a rejected pad; and this node, kept as the root's last child so that it receives
/// input first, swallows the pad's raw events before any screen or menu handles them. A pad that
/// identifies itself as another make (for example through Steam Input) cannot be told apart.
/// </summary>
public partial class NintendoControllerBlock : Node
{
    /// <summary>Nintendo's USB vendor ID.</summary>
    public const int Vendor = 0x057E;

    /// <summary>Device numbers Godot can give a controller (Input::JOYPADS_MAX).</summary>
    private const int Devices = 16;

    private static readonly HashSet<int> Rejected = new();

    /// <summary>True for Nintendo's vendor ID, or a name third-party Switch pads use.</summary>
    public static bool IsNintendo(string name, int vendor)
    {
        string lower = name.ToLowerInvariant();
        return vendor == Vendor || lower.Contains("nintendo") || lower.Contains("joy-con") || lower.Contains("switch");
    }

    private static int _reserved = -1;

    /// <summary>Takes a pad out of the shared actions for player 2, or none for -1, and rebinds the InputMap.</summary>
    public static void Reserve(int device)
    {
        _reserved = device;
        Apply();
    }

    /// <summary>True when the pad with this device number is being ignored.</summary>
    public static bool IsRejected(int device) => Rejected.Contains(device);

    /// <summary>Replaces the set of ignored device numbers and rebinds the InputMap to match.</summary>
    public static void Reject(IEnumerable<int> devices)
    {
        Rejected.Clear();
        Rejected.UnionWith(devices);
        Apply();
    }

    /// <summary>
    /// Rewrites each action's controller bindings: "any device" when nothing is rejected, otherwise one
    /// copy per allowed device number. Call again after the InputMap is reloaded.
    /// </summary>
    public static void Apply()
    {
        int[] allowed = Rejected.Count == 0 && _reserved < 0
            ? new[] { -1 }
            : Enumerable.Range(0, Devices).Where(device => !Rejected.Contains(device) && device != _reserved).ToArray();
        foreach (StringName action in InputMap.GetActions())
        {
            var bindings = new Dictionary<(bool Axis, int Code, int Sign), InputEvent>();
            foreach (InputEvent input in InputMap.ActionGetEvents(action))
            {
                if (input is InputEventJoypadButton button)
                    bindings[(false, (int)button.ButtonIndex, 0)] = input;
                else if (input is InputEventJoypadMotion motion)
                    bindings[(true, (int)motion.Axis, Math.Sign(motion.AxisValue))] = input;
                else
                    continue;
                InputMap.ActionEraseEvent(action, input);
            }
            foreach (InputEvent binding in bindings.Values)
                foreach (int device in allowed)
                {
                    var copy = (InputEvent)binding.Duplicate();
                    copy.Device = device;
                    InputMap.ActionAddEvent(action, copy);
                }
        }
    }

    /// <summary>Starts following connections, including pads plugged in before the game started.</summary>
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Input.Singleton.JoyConnectionChanged += OnConnectionChanged;
        GetParent().ChildOrderChanged += KeepLast;
        foreach (int device in Input.GetConnectedJoypads())
            OnConnectionChanged(device, true);
        KeepLast();
    }

    /// <summary>Releases subscriptions.</summary>
    public override void _ExitTree()
    {
        Input.Singleton.JoyConnectionChanged -= OnConnectionChanged;
        GetParent().ChildOrderChanged -= KeepLast;
    }

    /// <summary>Stops a rejected pad's event before anything else handles it.</summary>
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventJoypadButton or InputEventJoypadMotion && IsRejected(@event.Device))
            GetViewport().SetInputAsHandled();
    }

    /// <summary>Input runs from the last child backwards, so move back there once the tree is free.</summary>
    private void KeepLast() => Callable.From(() =>
    {
        if (IsInsideTree() && GetIndex() != GetParent().GetChildCount() - 1)
            GetParent().MoveChild(this, -1);
    }).CallDeferred();

    /// <summary>Adds a Nintendo pad to the ignored set, and forgets a number once its pad is gone.</summary>
    private void OnConnectionChanged(long device, bool connected)
    {
        int id = (int)device;
        bool reject = false;
        if (connected)
        {
            var info = Input.GetJoyInfo(id);
            int vendor = info.TryGetValue("vendor_id", out Variant value) ? ControllerGlyphCatalog.ParseId(value.ToString()) : 0;
            string raw = info.TryGetValue("raw_name", out Variant rawName) ? rawName.ToString() : "";
            reject = IsNintendo(Input.GetJoyName(id) + " " + raw, vendor);
        }
        if (reject ? Rejected.Add(id) : Rejected.Remove(id))
            Apply();
    }
}
