using Godot;
using System;

/// <summary>
/// The player's identity on this computer. Since 2026-12-16 there is no sign-in, no account server and no network
/// call: the game always has one local player, and saves are kept in <see cref="LocalSaveStore"/>.
/// <para>
/// The class keeps its old name and shape (<see cref="CurrentUser"/>, <see cref="OnProfileUpdated"/>) because the
/// session manager, the menu gate and the operative progression all ask it whether a player is "ready". It now
/// answers yes as soon as the game starts.
/// </para>
/// </summary>
public partial class AuthManager : Node
{
    /// <summary>The process-wide autoload; null after scene-tree teardown.</summary>
    public static AuthManager Instance { get; private set; }

    /// <summary>The one local player. Never null while the autoload is in the tree.</summary>
    public UserProfile CurrentUser { get; private set; }

    /// <summary>Raised once, just after start-up, so subscribers (the session manager) load the local saves.</summary>
    public event Action OnProfileUpdated;

    /// <summary>Registers the singleton and announces the local player after the whole autoload set exists.</summary>
    public override void _Ready()
    {
        Instance = this;
        CurrentUser = new UserProfile { Id = 1, Username = "Operative", Email = "", FirstName = "", LastName = "" };
        // Deferred so SessionManager, which loads after this node, has subscribed before the event fires.
        Callable.From(() => OnProfileUpdated?.Invoke()).CallDeferred();
    }

    /// <summary>Clears the singleton so a freed node is never used.</summary>
    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }
}

/// <summary>The local player's profile. Only the id and display name are used; the other fields stay empty.</summary>
public class UserProfile
{
    /// <summary>Always 1 for the local player.</summary>
    public int Id { get; set; }
    /// <summary>Display name shown in menus.</summary>
    public string Username { get; set; }
    /// <summary>Unused; kept empty.</summary>
    public string Email { get; set; }
    /// <summary>Unused; kept empty.</summary>
    public string FirstName { get; set; }
    /// <summary>Unused; kept empty.</summary>
    public string LastName { get; set; }
}
