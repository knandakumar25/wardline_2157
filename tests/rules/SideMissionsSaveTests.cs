using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using static Wardline.SaveStore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace AxiomForce.Tests;

/// <summary>
/// The save side of the side missions, against <see cref="InMemorySaveStore"/> (same commit rules as the real store):
/// rewards, which city's record a clear lands in, what the "Side missions" list reads back, and which city the world
/// resumes in after a level started from the list. Each test owns a fresh store and slot.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class SideMissionsSaveTests
{
    private InMemorySaveStore _store = null!;

    /// <summary>A fresh store per test.</summary>
    [GdUnit4.BeforeTest]
    public void Configure() { AccountDocs.Clear(); _store = new InMemorySaveStore(); }

    /// <summary>Creates a slot in Los Angeles with Mission 2 cleared.</summary>
    private int CreateCampaign()
    {
        int id = (_store.CreateSlot("side-mission-fixture")).Id;
        WorldStorage.SaveRecord(id, WorldSave.AfterMission(2), _store);
        return id;
    }

    /// <summary>The slot's shared reward totals.</summary>
    private CampaignProgressionState Progress(int session) =>
        CampaignProgressionState.FromSnapshot((_store.GetSlot(session))!);

    /// <summary>A Los Angeles level pays its Sparks once, then credits on repeats, and saves the clear to Los Angeles.</summary>
    [GdUnit4.TestCase]
    public void LosAngelesLevelPaysFirstClearThenRepeatCredits()
    {
        int session = CreateCampaign();
        var op = WorldCatalog.Definition.Content.Operations.Single(o => o.Id == "side_op_palace_vault");
        var before = Progress(session);

        var first = WorldTransactionService.CompleteOperation(session, op.Id, Guid.NewGuid().ToString(), store: _store);
        Assert.That(first.Status, Is.EqualTo(TransactionStatus.Success));
        var afterFirst = Progress(session);
        Assert.That(afterFirst.GlobalSparksBank, Is.EqualTo(before.GlobalSparksBank + op.FirstClearSparks));

        var repeat = WorldTransactionService.CompleteOperation(session, op.Id, Guid.NewGuid().ToString(), store: _store);
        Assert.That(repeat.Status, Is.EqualTo(TransactionStatus.Success));
        var afterRepeat = Progress(session);
        Assert.That(afterRepeat.GlobalSparksBank, Is.EqualTo(afterFirst.GlobalSparksBank), "Repeats pay no Sparks.");
        Assert.That(afterRepeat.CityCredits, Is.EqualTo(afterFirst.CityCredits + op.RepeatCredits));

        var home = (WorldStorage.LoadRecord(session, 3, _store))!;
        Assert.That(home.OperationClears![op.Id].AsInt32(), Is.EqualTo(2));
        Assert.That(home.Mission, Is.EqualTo(2), "A side level must not move campaign progress.");
    }

    /// <summary>A second city operation saves into that city's own record and leaves Los Angeles untouched.</summary>
    [GdUnit4.TestCase]
    public void SecondCityOperationSavesIntoItsOwnCity()
    {
        int session = CreateCampaign();
        WorldStorage.Travel(session, (WorldStorage.LoadRecord(session, 3, _store))!, BeirutCity.Definition, _store);

        var receipt = WorldTransactionService.CompleteOperation(session, "op_beirut_2", Guid.NewGuid().ToString(), store: _store);
        Assert.That(receipt.Status, Is.EqualTo(TransactionStatus.Success));

        var snapshot = (_store.GetSlot(session))!;
        Assert.That(WorldStorage.Read(snapshot, BeirutCity.Definition)!.OperationClears!["op_beirut_2"].AsInt32(), Is.EqualTo(1));
        Assert.That(WorldStorage.Read(snapshot)!.OperationClears?.ContainsKey("op_beirut_2") ?? false, Is.False,
            "The clear must not be saved into the Los Angeles record.");
    }

    /// <summary>The list reads each visited city's record, hides unvisited ones and shows saved clear counts.</summary>
    [GdUnit4.TestCase]
    public void ListReadsBackSavedRecordsAndHidesUnvisitedPlaces()
    {
        int session = CreateCampaign();
        WorldStorage.Travel(session, (WorldStorage.LoadRecord(session, 3, _store))!, BeirutCity.Definition, _store);
        WorldTransactionService.CompleteOperation(session, "op_beirut_2", Guid.NewGuid().ToString(), store: _store);
        WorldTransactionService.CompleteOperation(session, "side_op_solar_station_purge", Guid.NewGuid().ToString(), store: _store);

        var (home, records) = WorldStorage.LoadAllRecords(session, _store);
        Assert.That(records[BeirutCity.Definition], Is.Not.Null);
        Assert.That(records[KyotoCity.Definition], Is.Null, "Kyoto was never visited.");

        var list = SideMissionList.Entries(home, _ => true, c => records.TryGetValue(c, out var r) ? r : null);
        Assert.That(list.Single(e => e.Operation.Id == "op_beirut_2").Clears, Is.EqualTo(1));
        Assert.That(list.Single(e => e.Operation.Id == "side_op_solar_station_purge").Clears, Is.EqualTo(1));
        Assert.That(list.Any(e => e.City == KyotoCity.Definition), Is.False);
    }

    /// <summary>Choosing a level from the list sets the city the world resumes in, and changes nothing else in the record.</summary>
    [GdUnit4.TestCase]
    public void ChoosingALevelSetsTheCityTheWorldResumesIn()
    {
        int session = CreateCampaign();
        WorldStorage.Travel(session, (WorldStorage.LoadRecord(session, 3, _store))!, BeirutCity.Definition, _store);
        WorldStorage.SelectCityForOperation(session, WorldCatalog.Definition, _store);
        var home = (WorldStorage.LoadRecord(session, 3, _store))!;
        Assert.That(home.CurrentCity, Is.Null.Or.Empty);

        WorldStorage.SelectCityForOperation(session, BeirutCity.Definition, _store);
        var chosen = (WorldStorage.LoadRecord(session, 3, _store))!;
        Assert.That(chosen.CurrentCity, Is.EqualTo("beirut"));
        Assert.That(chosen.Mission, Is.EqualTo(home.Mission));
        Assert.That(chosen.Operative, Is.EqualTo(home.Operative));
        Assert.That((WorldStorage.LoadActive(session, 3, _store))!.World, Is.EqualTo(BeirutCity.Definition.Identity));

        WorldStorage.SelectCityForOperation(session, WorldCatalog.Definition, _store);
        Assert.That((WorldStorage.LoadActive(session, 3, _store))!.World, Is.EqualTo(WorldCatalog.Identity));
    }
}
