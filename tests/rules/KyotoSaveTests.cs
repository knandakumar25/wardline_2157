using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using static Wardline.SaveStore;
using System;
using System.Threading.Tasks;

namespace AxiomForce.Tests;

/// <summary>
/// City travel on an account save slot (2026-11-18), against <see cref="InMemorySaveStore"/>
/// (same commit rules as the server). Each test owns a fresh store and slot.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class KyotoSaveTests
{
    private InMemorySaveStore _store = null!;

    /// <summary>A fresh store per test.</summary>
    [GdUnit4.BeforeTest]
    public void Configure() { AccountDocs.Clear(); _store = new InMemorySaveStore(); }

    /// <summary>Creates a slot that starts in Los Angeles after Mission 2.</summary>
    private int CreateCampaign()
    {
        int id = (_store.CreateSlot("kyoto-save-fixture")).Id;
        WorldStorage.SaveRecord(id, WorldSave.AfterMission(2), _store);
        return id;
    }

    /// <summary>The slot's shared reward totals.</summary>
    private int Sparks(int session) =>
        CampaignProgressionState.FromSnapshot((_store.GetSlot(session))!).GlobalSparksBank;

    [GdUnit4.TestCase]
    public void TravelStoresEachCitySeparatelyAndResumesInTheRightOne()
    {
        int session = CreateCampaign();
        var home = (WorldStorage.LoadRecord(session, 3, _store))!;

        var kyoto = WorldStorage.Travel(session, home, KyotoCity.Definition, _store).Arrival;
        Assert.That(kyoto.World, Is.EqualTo(KyotoCity.Definition.Identity));
        Assert.That((WorldStorage.LoadRecord(session, 3, _store))!.CurrentCity, Is.EqualTo("kyoto"));
        Assert.That((WorldStorage.LoadActive(session, 3, _store))!.World, Is.EqualTo(KyotoCity.Definition.Identity));
        Assert.That((_store.GetSlot(session))!.Docs.ContainsKey(WorldStorage.DocKey(KyotoCity.Definition)), Is.True);

        var receipt = WorldTransactionService.CompleteQuest(session, "kq_gion_01", null, Guid.NewGuid().ToString(), _store);
        Assert.That(receipt.Status, Is.EqualTo(TransactionStatus.Success));
        var active = (WorldStorage.LoadActive(session, 3, _store))!;
        Assert.That(active.CompletedQuests!.ContainsKey("kq_gion_01"), Is.True);
        Assert.That((WorldStorage.LoadRecord(session, 3, _store))!.CompletedQuests!.ContainsKey("kq_gion_01"), Is.False);

        var back = WorldStorage.Travel(session, active, WorldCatalog.Definition, _store).Arrival;
        Assert.That(back.World, Is.EqualTo(WorldCatalog.Identity));
        var resumed = (WorldStorage.LoadActive(session, 3, _store))!;
        Assert.That(resumed.World, Is.EqualTo(WorldCatalog.Identity));
        Assert.That(resumed.CurrentCity, Is.Null.Or.Empty);

        var again = WorldStorage.Travel(session, resumed, KyotoCity.Definition, _store).Arrival;
        Assert.That(again.CompletedQuests!.ContainsKey("kq_gion_01"), Is.True, "Kyoto progress must survive leaving and returning.");
    }

    [GdUnit4.TestCase]
    public void FinishingACampaignMissionFromACityReturnsToLosAngeles()
    {
        int session = CreateCampaign();
        WorldStorage.Travel(session, (WorldStorage.LoadRecord(session, 3, _store))!, KyotoCity.Definition, _store);
        var settled = CampaignSettlement.Save(session, 3, 0, Guid.NewGuid().ToString(), _store);
        Assert.That(settled.Status, Is.EqualTo(CompletionSaveStatus.Saved));
        var state = (WorldStorage.LoadActive(session, 4, _store))!;
        Assert.That(state.World, Is.EqualTo(WorldCatalog.Identity));
        Assert.That(state.CurrentCity, Is.Null.Or.Empty);
    }

    [GdUnit4.TestCase]
    public void OperationRewardIsPaidOncePerTokenAndLeavesCampaignLevelAlone()
    {
        int session = CreateCampaign();
        WorldStorage.Travel(session, (WorldStorage.LoadRecord(session, 3, _store))!, KyotoCity.Definition, _store);
        int before = Sparks(session);
        string token = Guid.NewGuid().ToString();

        var first = WorldTransactionService.CompleteOperation(session, "op_kyoto_kamo_locks", token, store: _store);
        var retry = WorldTransactionService.CompleteOperation(session, "op_kyoto_kamo_locks", token, store: _store);
        Assert.That(first.Status, Is.EqualTo(TransactionStatus.Success));
        Assert.That(retry.Status, Is.EqualTo(TransactionStatus.AlreadyCommitted));
        Assert.That(Sparks(session), Is.EqualTo(before + 250));

        var state = (WorldStorage.LoadActive(session, 3, _store))!;
        Assert.That(state.OperationClears!["op_kyoto_kamo_locks"].AsInt32(), Is.EqualTo(1));
        Assert.That((_store.GetSlot(session))!.Slot.CurrentLevel, Is.EqualTo(1), "A city operation must not advance the campaign.");
    }

    [GdUnit4.TestCase]
    public void OperationCannotBeCreditedToACityNeverVisited()
    {
        int session = CreateCampaign();
        var receipt = WorldTransactionService.CompleteOperation(session, "op_kyoto_kamo_locks", Guid.NewGuid().ToString(), store: _store);
        Assert.That(receipt.Status, Is.EqualTo(TransactionStatus.PrerequisitesNotMet));
    }
}
