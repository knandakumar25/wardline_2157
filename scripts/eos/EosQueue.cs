using System.Collections.Generic;
using System.Threading.Tasks;

namespace AxiomForce.Eos;

/// <summary>
/// Holds achievements and stats until EOS can take them, then sends them. Pure logic with no Godot types, so
/// the NUnit tests in <c>tests/AxiomForce.EosTests</c> can run it. Not thread safe: call it from one thread.
/// <para>
/// Rules: an achievement is sent once and kept until accepted; a stat keeps only its highest value (they are
/// running totals); a failed send keeps the item for the next flush; nothing here throws.
/// </para>
/// </summary>
public sealed class EosQueue
{
    private readonly HashSet<string> _achievements = new();
    private readonly Dictionary<string, int> _stats = new();

    /// <summary>Achievement ids not yet accepted by EOS.</summary>
    public int PendingAchievements => _achievements.Count;

    /// <summary>Stats not yet accepted by EOS.</summary>
    public int PendingStats => _stats.Count;

    /// <summary>Remembers an achievement to send. Empty ids are ignored.</summary>
    public void Unlock(string achievementId)
    {
        if (!string.IsNullOrWhiteSpace(achievementId)) _achievements.Add(achievementId);
    }

    /// <summary>Remembers a stat total to send; a lower value than one already waiting is ignored.</summary>
    public void SetStat(string statName, int amount)
    {
        if (string.IsNullOrWhiteSpace(statName)) return;
        if (!_stats.TryGetValue(statName, out int current) || amount > current) _stats[statName] = amount;
    }

    /// <summary>
    /// Sends everything waiting to <paramref name="backend"/>. An item the backend refuses, or that makes it
    /// throw, stays queued. Returns how many items were accepted.
    /// </summary>
    public async Task<int> FlushAsync(IEosBackend backend)
    {
        int sent = 0;
        foreach (string id in new List<string>(_achievements))
            if (await TryAsync(() => backend.UnlockAchievementAsync(id))) { _achievements.Remove(id); sent++; }
        foreach (var pair in new List<KeyValuePair<string, int>>(_stats))
            if (await TryAsync(() => backend.IngestStatAsync(pair.Key, pair.Value)))
            {
                // Keep a higher total that arrived while this one was in flight.
                if (_stats.TryGetValue(pair.Key, out int now) && now == pair.Value) _stats.Remove(pair.Key);
                sent++;
            }
        return sent;
    }

    /// <summary>Runs one send, treating an exception as a refusal.</summary>
    private static async Task<bool> TryAsync(System.Func<Task<bool>> send)
    {
        try { return await send(); }
        catch { return false; }
    }
}
