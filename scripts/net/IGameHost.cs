namespace Wardline;

/// <summary>
/// The service that runs a server's games and says who may join. Without one, a server takes whoever connects.
/// </summary>
public interface IGameHost
{
    /// <summary>The mission the service wants played, such as "mission3"; null until it asks for a game.</summary>
    string Scene { get; }

    /// <summary>True once the service has been told the game is ready for players.</summary>
    bool Active { get; }

    /// <summary>True when the service wants the server shut down.</summary>
    bool Stopping { get; }

    /// <summary>Tells the service this process is listening. Safe to call again.</summary>
    void Ready(int port);

    /// <summary>Tells the service the requested mission is loaded.</summary>
    void Activate();

    /// <summary>True if the ticket was given to a player for this game and is unused.</summary>
    bool Accept(string ticket);

    /// <summary>Gives up the place of a player who left.</summary>
    void Remove(string ticket);

    /// <summary>The game is over: tells the service and ends the server.</summary>
    void Ended();
}
