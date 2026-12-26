using Godot;

namespace Wardline;

/// <summary>Autoload: persistent application state.</summary>
public partial class GameManager : Node
{
    /// <summary>The application states.</summary>
    public enum State { MainMenu, StoryIntro, Gameplay, Paused, GameOver }

    /// <summary>Raised when the state changes, with the new <see cref="State"/>.</summary>
    [Signal] public delegate void StateChangedEventHandler(State newState);

    /// <summary>The running autoload.</summary>
    public static GameManager Instance { get; private set; }

    public State CurrentState { get; private set; } = State.MainMenu;
    public string PlayerUsername { get; set; } = "";
    public int PlayerLevel { get; set; } = 1;

    /// <summary>Keeps the manager running while the tree is paused.</summary>
    public GameManager() => ProcessMode = ProcessModeEnum.Always;

    /// <summary>Registers the singleton.</summary>
    public override void _EnterTree() => Instance = this;

    /// <summary>Clears the singleton.</summary>
    public override void _ExitTree()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Changes state and announces it; unknown values are ignored.</summary>
    public void SetGameState(State newState)
    {
        if (!System.Enum.IsDefined(newState))
        {
            GD.PushWarning($"GameManager ignored unknown game state: {(int)newState}");
            return;
        }
        if (CurrentState == newState)
            return;
        CurrentState = newState;
        EmitSignal(SignalName.StateChanged, (int)newState);
    }
}
