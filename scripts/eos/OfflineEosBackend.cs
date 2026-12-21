using System.Threading.Tasks;

namespace AxiomForce.Eos;

/// <summary>
/// The backend used when Epic's SDK, its settings or a network are not available, and in every test and
/// headless run. It accepts nothing, so <see cref="EosQueue"/> keeps the data until a real backend connects.
/// </summary>
public sealed class OfflineEosBackend : IEosBackend
{
    /// <summary>Always fails: there is nothing to connect to.</summary>
    public Task<bool> ConnectAsync() => Task.FromResult(false);

    /// <summary>Always fails: not connected.</summary>
    public Task<bool> UnlockAchievementAsync(string achievementId) => Task.FromResult(false);

    /// <summary>Always fails: not connected.</summary>
    public Task<bool> IngestStatAsync(string statName, int amount) => Task.FromResult(false);
}
