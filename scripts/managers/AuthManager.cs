using Godot;

namespace Wardline;

/// <summary>
/// Autoload: the player's identity on this computer. There is one local player and no network call.
/// The session manager, menu gate and progression ask it whether a player is ready.
/// </summary>
public partial class AuthManager : Node
{
    /// <summary>Raised once, just after start-up, so subscribers load the local saves.</summary>
    [Signal] public delegate void ProfileUpdatedEventHandler();

    /// <summary>The running autoload.</summary>
    public static AuthManager Instance { get; private set; }

    /// <summary>The one local player; never empty once ready.</summary>
    public Godot.Collections.Dictionary CurrentUser { get; } = new();

    /// <summary>Registers the singleton.</summary>
    public override void _EnterTree() => Instance = this;

    /// <summary>Announces the local player after every autoload exists.</summary>
    public override void _Ready()
    {
        CurrentUser["id"] = 1;
        CurrentUser["username"] = "Operative";
        CurrentUser["email"] = "";
        CurrentUser["first_name"] = "";
        CurrentUser["last_name"] = "";
        // Deferred so SessionManager, which loads after this node, has subscribed first.
        Callable.From(() => EmitSignal(SignalName.ProfileUpdated)).CallDeferred();
    }

    /// <summary>Clears the singleton.</summary>
    public override void _ExitTree()
    {
        if (Instance == this)
            Instance = null;
    }
}
