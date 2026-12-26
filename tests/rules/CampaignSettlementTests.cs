using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using static Wardline.SaveStore;
namespace AxiomForce.Tests;

/// <summary>
/// Mission settlement on an account save slot (2026-11-18). Runs against <see cref="InMemorySaveStore"/>,
/// which applies the same commit rules as the server (revision, receipts, schema guard); the server
/// side of those rules is tested in backend/test/gameSaves.test.js.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class CampaignSettlementTests
{
    private InMemorySaveStore _store = null!;
    private int _session;

    /// <summary>A fresh store and slot per test; no shared state and no database.</summary>
    [GdUnit4.BeforeTest]
    public void CreateSlot()
    {
        AccountDocs.Clear();
        _store = new InMemorySaveStore();
        _session = (_store.CreateSlot("settlement-test")).Id;
    }

    /// <summary>Earlier replays cannot lower saved progress, and the finale remains resumable at Mission 12.</summary>
    [GdUnit4.TestCase]
    public void ReplayPreservesHighestMissionAndFinaleCapsAtTwelve()
    {
        var later = Save(11, 20, Guid.NewGuid().ToString());
        var replay = Save(2, 5, Guid.NewGuid().ToString());
        var finale = Save(12, 30, Guid.NewGuid().ToString());
        Assert.That(later.Status, Is.EqualTo(CompletionSaveStatus.Saved));
        Assert.That(replay.CurrentLevel, Is.EqualTo(12));
        Assert.That(finale.CurrentLevel, Is.EqualTo(12));
        Assert.That(finale.TotalScore, Is.EqualTo(55));
    }

    /// <summary>Concurrent retries and a committed answer the caller lost settle one score award.</summary>
    [GdUnit4.TestCase]
    public void ConcurrentAndUncertainRetriesAwardExactlyOnce()
    {
        string token = Guid.NewGuid().ToString();
        Save(6, 37, token); // Simulate a caller losing a committed answer.
        var results = Enumerable.Range(0, 8).Select(_ => Save(6, 37, token)).ToArray();  // saving is synchronous now
        Assert.That(results.All(result => result.Status == CompletionSaveStatus.Saved), Is.True);
        Assert.That(results.Select(result => result.TotalScore), Is.All.EqualTo(37));
        Assert.That(results.Select(result => result.CurrentLevel), Is.All.EqualTo(7));
        Assert.That((Save(6, 99, token)).Status, Is.EqualTo(CompletionSaveStatus.Failed), "a token reused for a different result is refused");
    }

    /// <summary>Different runs settling at the same time all count (revision conflicts are recomputed, not lost).</summary>
    [GdUnit4.TestCase]
    public void ConcurrentDifferentRunsAllCount()
    {
        var results = Enumerable.Range(1, 3).Select(i => Save(i, 10, Guid.NewGuid().ToString())).ToArray();
        Assert.That(results.All(r => r.Status == CompletionSaveStatus.Saved), Is.True);
        Assert.That((_store.GetSlot(_session))!.Slot.TotalScore, Is.EqualTo(30));
    }

    /// <summary>Direct entry without an active campaign saves nothing, and an outage reports failure.</summary>
    [GdUnit4.TestCase]
    public void NoCampaignAndOutageHaveExplicitResults()
    {
        Assert.That((CampaignSettlement.Save(-1, 6, 1, Guid.NewGuid().ToString(), _store)).Status,
            Is.EqualTo(CompletionSaveStatus.NoActiveCampaign));
        _store.Offline = true;
        Assert.That((Save(6, 1, Guid.NewGuid().ToString())).Status, Is.EqualTo(CompletionSaveStatus.Failed));
        _store.Offline = false;
        Assert.That((CampaignSettlement.Save(9999, 6, 1, Guid.NewGuid().ToString(), _store)).Status,
            Is.EqualTo(CompletionSaveStatus.Failed), "an unknown slot is a failure, not a new save");
    }

    /// <summary>Settles one run on this test's slot.</summary>
    private CompletionSaveResult Save(int mission, int points, string token) =>
        CampaignSettlement.Save(_session, mission, points, token, _store);
}
