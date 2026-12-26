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
/// The game-side save layer (2026-11-18): the in-memory store's commit rules match the server's
/// (backend/test/gameSaves.test.js), and <see cref="SlotTransaction"/> recomputes on a revision
/// conflict instead of losing a write.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class SaveStoreTests
{
    private InMemorySaveStore _store = null!;
    private int _slot;

    /// <summary>A fresh store and slot per test.</summary>
    [GdUnit4.BeforeTest]
    public void Create()
    {
        AccountDocs.Clear();
        _store = new InMemorySaveStore();
        _slot = (_store.CreateSlot("store-test")).Id;
    }

    /// <summary>Receipts are checked before the revision, a mismatched receipt is refused, and a stale revision conflicts.</summary>
    [GdUnit4.TestCase]
    public void CommitRulesMatchTheServer()
    {
        string token = Guid.NewGuid().ToString();
        var first = _store.Commit(_slot, new SlotCommit(0) { Token = token, ReceiptKind = "quest", ReceiptJson = "{\"q\":1}", ScoreAdd = 5 });
        Assert.That(first.Outcome, Is.EqualTo(CommitOutcome.Committed));
        Assert.That(first.Snapshot!.Slot.Revision, Is.EqualTo(1));
        var retry = _store.Commit(_slot, new SlotCommit(0) { Token = token, ReceiptKind = "quest", ReceiptJson = "{ \"q\": 1 }", ScoreAdd = 5 });
        Assert.That(retry.Outcome, Is.EqualTo(CommitOutcome.AlreadyCommitted), "same token and same receipt (spacing ignored) is a no-op");
        Assert.That(retry.Snapshot!.Slot.TotalScore, Is.EqualTo(5));
        Assert.That((_store.Commit(_slot, new SlotCommit(1) { Token = token, ReceiptKind = "quest", ReceiptJson = "{\"q\":2}" })).Outcome, Is.EqualTo(CommitOutcome.ReceiptMismatch));
        var stale = _store.Commit(_slot, new SlotCommit(0) { ScoreAdd = 1 });
        Assert.That(stale.Outcome, Is.EqualTo(CommitOutcome.RevisionConflict));
        Assert.That(stale.Snapshot!.Slot.Revision, Is.EqualTo(1), "a conflict returns the current slot");
        Assert.That((_store.Commit(_slot, new SlotCommit(1) { LevelAtLeast = 4 })).Snapshot!.Slot.CurrentLevel, Is.EqualTo(4));
        Assert.That((_store.Commit(_slot, new SlotCommit(2) { LevelAtLeast = 2 })).Snapshot!.Slot.CurrentLevel, Is.EqualTo(4), "levels never go down");
        Assert.That((_store.Commit(9999, new SlotCommit(0))).Outcome, Is.EqualTo(CommitOutcome.NotFound));
    }

    /// <summary>Two different saves racing on one slot both land: the loser reloads and recomputes.</summary>
    [GdUnit4.TestCase]
    public void ConflictingWritesAreRecomputedNotLost()
    {
        var la = WorldSave.AfterMission(2);
        WorldStorage.SaveRecord(_slot, la, _store);
        var results = new[] {
            SlotTransaction.Run(_store, _slot, s => new SlotCommit(s.Slot.Revision) { ScoreAdd = 10 }),
            SlotTransaction.Run(_store, _slot, s => new SlotCommit(s.Slot.Revision) { ScoreAdd = 20 }),
            SlotTransaction.Run(_store, _slot, s => new SlotCommit(s.Slot.Revision) { CollectablesAdd = 1 }) };
        Assert.That(results.All(r => r.Outcome == CommitOutcome.Committed), Is.True);
        var slot = (_store.GetSlot(_slot))!.Slot;
        Assert.That(slot.TotalScore, Is.EqualTo(30));
        Assert.That(slot.Collectables, Is.EqualTo(1));
        Assert.That(WorldStorage.LoadRecord(_slot, 3, _store)!.ValueEquals(la), Is.True, "unrelated documents survive");
    }

    /// <summary>A plan that decides not to write returns without committing anything.</summary>
    [GdUnit4.TestCase]
    public void APlanCanStopWithoutWriting()
    {
        var result = SlotTransaction.Run(_store, _slot, _ => null);
        Assert.That(result.Outcome, Is.EqualTo(CommitOutcome.Committed));
        Assert.That((_store.GetSlot(_slot))!.Slot.Revision, Is.EqualTo(0));
    }

    /// <summary>A new campaign's progression starts from the account's operative progression, then stays per slot.</summary>
    [GdUnit4.TestCase]
    public void NewCampaignProgressionStartsFromTheAccount()
    {
        AccountDocs.ReplaceAll(new Dictionary<string, string> { ["operative_progression"] = "{\"GlobalSparksBank\":900,\"Operatives\":{}}" });
        var fresh = CampaignProgressionState.FromSnapshot((_store.GetSlot(_slot))!);
        Assert.That(fresh.GlobalSparksBank, Is.EqualTo(900));
        _store.Commit(_slot, new SlotCommit(0) { Docs = [.. new[] { new CampaignProgressionState { GlobalSparksBank = 10 }.ToDoc() }] });
        Assert.That(CampaignProgressionState.FromSnapshot((_store.GetSlot(_slot))!).GlobalSparksBank, Is.EqualTo(10));
        AccountDocs.Clear();
    }

    /// <summary>An outage fails reads with a player-safe message and commits with a Failed outcome.</summary>
    [GdUnit4.TestCase]
    public void OutagesAreReportedNotHidden()
    {
        _store.Offline = true;
        Assert.That(_store.ListSlots(), Is.Empty);
        Assert.That(_store.LastError, Is.Not.Empty);
        Assert.That((SlotTransaction.Run(_store, _slot, s => new SlotCommit(s.Slot.Revision))).Outcome, Is.EqualTo(CommitOutcome.Failed));
    }
}
