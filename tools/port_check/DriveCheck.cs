using Godot;

namespace Wardline;

/// <summary>
/// Temporary port aid: loads the scene named after "--" as the current scene, presses the game's
/// actions in turn and moves the player forward so encounters, hazards and exits run. It reports
/// nothing itself; script errors in the output are the result.
/// </summary>
public partial class DriveCheck : Node
{
    private const int Frames = 2400;
    private int _frame;
    private string _pressed;
    private Godot.Collections.Array<StringName> _actions;

    /// <summary>Loads the requested scene beside this node.</summary>
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _actions = new();
        foreach (StringName action in InputMap.GetActions())
        {
            string name = action;
            if (!name.StartsWith("ui_") && name != "escape" && !name.Contains("pause"))
                _actions.Add(action);
        }
        Callable.From(Load).CallDeferred();
    }

    /// <summary>Adds the scene and makes it the current one.</summary>
    private void Load()
    {
        var scene = GD.Load<PackedScene>(OS.GetCmdlineUserArgs()[0]).Instantiate();
        GetTree().Root.AddChild(scene);
        GetTree().CurrentScene = scene;
    }

    /// <summary>Holds one action for half a second at a time and advances the player each second.</summary>
    public override void _PhysicsProcess(double delta)
    {
        _frame++;
        if (_frame % 30 == 0)
        {
            if (_pressed != null)
                Input.ActionRelease(_pressed);
            _pressed = _actions[(_frame / 30) % _actions.Count];
            Input.ActionPress(_pressed);
        }
        if (_frame % 60 == 0 && GetTree().CurrentScene is { } scene && FindPlayer(scene) is { } player)
            player.GlobalPosition += new Vector2(900, -40);
        // Cinematics freeze their level until they end, so end each one a few seconds in.
        if (_frame % 240 == 120 && GetTree().CurrentScene is { } playing)
            FinishCinematics(playing);
        if (_frame == Frames)
        {
            Node2D found = GetTree().CurrentScene is { } last ? FindPlayer(last) : null;
            GD.Print($"DriveCheck: player {found?.GetType().Name ?? "none"} at {found?.GlobalPosition}");
            if (GetTree().CurrentScene?.FindChild("Play", true, false) is CyberButton play)
                GD.Print($"DriveCheck: play button '{play.MainText}' '{play.IndexText}'");
            GD.Print($"DriveCheck: jump is bound to '{InputPromptService.Instance.Binding("jump", false)}'");
            GD.Print($"DriveCheck: done, scene now {GetTree().CurrentScene?.SceneFilePath}");
            GetTree().Quit();
        }
    }

    /// <summary>Calls Finish on every overlay below a node that has one, and says which.</summary>
    private static void FinishCinematics(Node node)
    {
        foreach (Node child in node.GetChildren())
            FinishCinematics(child);
        if (node is CanvasLayer or Control && node.HasMethod("Finish"))
        {
            GD.Print($"DriveCheck: finishing {node.GetType().Name}");
            node.Call("Finish");
        }
    }

    /// <summary>The first character body that is one of the player classes.</summary>
    private static Node2D FindPlayer(Node node)
    {
        if (node is BaseCharacter or CyberShogun or PalaceOperative or IsometricOperative or ExplorationPlayer)
            return (Node2D)node;
        foreach (Node child in node.GetChildren())
        {
            if (FindPlayer(child) is { } found)
                return found;
        }
        return null;
    }
}
