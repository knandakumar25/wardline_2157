using System.Threading.Tasks;

namespace AxiomForce.Eos;

/// <summary>
/// What the game needs from Epic Online Services: a silent connection, achievement unlocks and stat
/// totals. Everything else (sign-in screens, cloud saves, leaderboards, presence) is deliberately absent.
/// The game talks to this interface only, so tests and builds without Epic's SDK use
/// <see cref="OfflineEosBackend"/>.
/// </summary>
public interface IEosBackend
{
    /// <summary>
    /// Connects with an anonymous device id (no Epic account, no screen). Returns true when EOS accepted
    /// the connection, false on any failure. Never throws; being offline is normal for this game.
    /// </summary>
    Task<bool> ConnectAsync();

    /// <summary>Unlocks one achievement. Returns true when EOS accepted the request.</summary>
    Task<bool> UnlockAchievementAsync(string achievementId);

    /// <summary>Sets a stat to a running total. Returns true when EOS accepted the request.</summary>
    Task<bool> IngestStatAsync(string statName, int amount);

    /// <summary>Called every frame by <c>EosService</c>; the SDK needs it to deliver its callbacks. Default: nothing.</summary>
    void Tick() { }

    /// <summary>Called when the game quits so the SDK can release itself. Default: nothing.</summary>
    void Shutdown() { }
}
