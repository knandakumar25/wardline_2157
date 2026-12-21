using System.Collections.Generic;
using System.Text.Json;

namespace AxiomForce.Eos;

/// <summary>
/// Remembers how much of each stat EOS has already been given. The game tracks running totals, but EOS's
/// <c>IngestStat</c> adds an amount to a stat that the portal defines with SUM aggregation, so only the increase
/// since the last accepted send may be sent. Pure logic with no Godot types; saved as JSON by the SDK backend.
/// </summary>
public sealed class StatLedger
{
    private readonly Dictionary<string, int> _sent = new();

    /// <summary>The amount still to send to bring EOS up to <paramref name="total"/>; zero when nothing is new.</summary>
    public int Delta(string statName, int total)
        => _sent.TryGetValue(statName, out int sent) ? System.Math.Max(0, total - sent) : System.Math.Max(0, total);

    /// <summary>Records that EOS accepted the stat up to <paramref name="total"/>.</summary>
    public void Confirm(string statName, int total)
    {
        if (!_sent.TryGetValue(statName, out int sent) || total > sent) _sent[statName] = total;
    }

    /// <summary>Serialises the ledger so a later session does not send the same amounts again.</summary>
    public string ToJson() => JsonSerializer.Serialize(_sent);

    /// <summary>Reads a saved ledger. Damaged or empty text gives an empty ledger instead of an exception.</summary>
    public static StatLedger FromJson(string json)
    {
        var ledger = new StatLedger();
        try
        {
            var data = JsonSerializer.Deserialize<Dictionary<string, int>>(json);
            if (data != null)
                foreach (var pair in data)
                    if (pair.Value > 0) ledger._sent[pair.Key] = pair.Value;
        }
        catch (System.Exception) { /* damaged file: start again */ }
        return ledger;
    }
}
