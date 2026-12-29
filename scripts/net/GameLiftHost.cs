#if GAMELIFT
using Aws.GameLift;
using Aws.GameLift.Server;
using Aws.GameLift.Server.Model;
using Godot;

namespace Wardline;

/// <summary>
/// Runs a server under Amazon GameLift Servers. Built only for development, and only when the SDK library is in
/// third_party/gamelift. The connection details come from the environment, set by tools/online_server.ps1.
/// </summary>
public sealed class GameLiftHost : IGameHost
{
    // The SDK calls back on its own threads; the server reads these on its own.
    private volatile string _scene;
    private volatile bool _stopping;
    private bool _ready;

    /// <inheritdoc/>
    public string Scene => _scene;

    /// <inheritdoc/>
    public bool Active { get; private set; }

    /// <inheritdoc/>
    public bool Stopping => _stopping;

    /// <inheritdoc/>
    public void Ready(int port)
    {
        if (_ready)
            return;
        _ready = true;
        var server = new ServerParameters(Setting("GAMELIFT_SDK_WEBSOCKET_URL"), Setting("GAMELIFT_SDK_PROCESS_ID"),
            Setting("GAMELIFT_SDK_HOST_ID"), Setting("GAMELIFT_SDK_FLEET_ID"), Setting("GAMELIFT_SDK_AUTH_TOKEN"));
        var process = new ProcessParameters(
            game => _scene = game.GameProperties.TryGetValue("scene", out string scene) ? scene : "mission1",
            _ => { },
            () => _stopping = true,
            () => true,
            port,
            new LogParameters());
        if (!Check(GameLiftServerAPI.InitSDK(server), "start") || !Check(GameLiftServerAPI.ProcessReady(process), "report ready"))
            _stopping = true;
    }

    /// <inheritdoc/>
    public void Activate()
    {
        Active = true;
        if (!Check(GameLiftServerAPI.ActivateGameSession(), "start the game"))
            _stopping = true;
    }

    /// <inheritdoc/>
    public bool Accept(string ticket) => Check(GameLiftServerAPI.AcceptPlayerSession(ticket), "let a player in");

    /// <inheritdoc/>
    public void Remove(string ticket) => Check(GameLiftServerAPI.RemovePlayerSession(ticket), "free a place");

    /// <inheritdoc/>
    public void Ended()
    {
        Check(GameLiftServerAPI.ProcessEnding(), "end the game");
        GameLiftServerAPI.Destroy();
        ((SceneTree)Engine.GetMainLoop()).Quit();
    }

    /// <summary>A setting from the environment; empty if it is missing.</summary>
    private static string Setting(string name) => System.Environment.GetEnvironmentVariable(name) ?? "";

    /// <summary>Reports a failed call, without its details, which could hold the token.</summary>
    private static bool Check(GenericOutcome outcome, string what)
    {
        if (!outcome.Success)
            GD.PushError($"Online: GameLift could not {what}: {outcome.Error?.ErrorName}");
        return outcome.Success;
    }
}
#endif
