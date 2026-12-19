using System;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

/// <summary>
/// The save side of the side missions, against <see cref="InMemorySaveStore"/> (same commit rules as the real store):
/// rewards, which city's record a clear lands in, what the "Side missions" list reads back, and which city the world
/// resumes in after a level started from the list. Each test owns a fresh store and slot.
/// </summary>
[TestFixture]
public class SideMissionsSaveTests
{
    private InMemorySaveStore _store = null!;

    /// <summary>A fresh store per test.</summary>
    [SetUp]
    public void Configure() { AccountDocs.Clear(); _store = new InMemorySaveStore(); }

    /// <summary>Creates a slot in Los Angeles with Mission 2 cleared.</summary>
    private async Task<int> CreateCampaignAsync()
    {
        int id = (await _store.CreateSlotAsync("side-mission-fixture")).Id;
        await WorldStorage.SaveAsync(id, WorldSave.AfterMission(2), _store);
        return id;
    }

    /// <summary>The slot's shared reward totals.</summary>
    private async Task<CampaignProgressionState> ProgressAsync(int session) =>
        CampaignProgressionState.FromSnapshot((await _store.GetSlotAsync(session))!);

    /// <summary>A Los Angeles level pays its Sparks once, then credits on repeats, and saves the clear to Los Angeles.</summary>
    [Test]
    public async Task LosAngelesLevelPaysFirstClearThenRepeatCredits()
    {
        int session = await CreateCampaignAsync();
        var op = WorldCatalog.Definition.Content.Operations.Single(o => o.Id == "side_op_palace_vault");
        var before = await ProgressAsync(session);

        var first = await WorldTransactionService.CompleteOperationAsync(session, op.Id, Guid.NewGuid().ToString(), store: _store);
        Assert.That(first.Status, Is.EqualTo(TransactionStatus.Success));
        var afterFirst = await ProgressAsync(session);
        Assert.That(afterFirst.GlobalSparksBank, Is.EqualTo(before.GlobalSparksBank + op.FirstClearSparks));

        var repeat = await WorldTransactionService.CompleteOperationAsync(session, op.Id, Guid.NewGuid().ToString(), store: _store);
        Assert.That(repeat.Status, Is.EqualTo(TransactionStatus.Success));
        var afterRepeat = await ProgressAsync(session);
        Assert.That(afterRepeat.GlobalSparksBank, Is.EqualTo(afterFirst.GlobalSparksBank), "Repeats pay no Sparks.");
        Assert.That(afterRepeat.CityCredits, Is.EqualTo(afterFirst.CityCredits + op.RepeatCredits));

        var home = (await WorldStorage.LoadAsync(session, 3, _store))!;
        Assert.That(home.OperationClears![op.Id], Is.EqualTo(2));
        Assert.That(home.Mission, Is.EqualTo(2), "A side level must not move campaign progress.");
    }

    /// <summary>A second city operation saves into that city's own record and leaves Los Angeles untouched.</summary>
    [Test]
    public async Task SecondCityOperationSavesIntoItsOwnCity()
    {
        int session = await CreateCampaignAsync();
        await WorldStorage.TravelAsync(session, (await WorldStorage.LoadAsync(session, 3, _store))!, BeirutCity.Definition, _store);

        var receipt = await WorldTransactionService.CompleteOperationAsync(session, "op_beirut_2", Guid.NewGuid().ToString(), store: _store);
        Assert.That(receipt.Status, Is.EqualTo(TransactionStatus.Success));

        var snapshot = (await _store.GetSlotAsync(session))!;
        Assert.That(WorldStorage.Read(snapshot, BeirutCity.Definition)!.OperationClears!["op_beirut_2"], Is.EqualTo(1));
        Assert.That(WorldStorage.Read(snapshot)!.OperationClears?.ContainsKey("op_beirut_2") ?? false, Is.False,
            "The clear must not be saved into the Los Angeles record.");
    }

    /// <summary>The list reads each visited city's record, hides unvisited ones and shows saved clear counts.</summary>
    [Test]
    public async Task ListReadsBackSavedRecordsAndHidesUnvisitedPlaces()
    {
        int session = await CreateCampaignAsync();
        await WorldStorage.TravelAsync(session, (await WorldStorage.LoadAsync(session, 3, _store))!, BeirutCity.Definition, _store);
        await WorldTransactionService.CompleteOperationAsync(session, "op_beirut_2", Guid.NewGuid().ToString(), store: _store);
        await WorldTransactionService.CompleteOperationAsync(session, "side_op_solar_station_purge", Guid.NewGuid().ToString(), store: _store);

        var (home, records) = await WorldStorage.LoadAllRecordsAsync(session, _store);
        Assert.That(records[BeirutCity.Definition], Is.Not.Null);
        Assert.That(records[KyotoCity.Definition], Is.Null, "Kyoto was never visited.");

        var list = SideMissionList.Entries(home, _ => true, c => records.TryGetValue(c, out var r) ? r : null);
        Assert.That(list.Single(e => e.Operation.Id == "op_beirut_2").Clears, Is.EqualTo(1));
        Assert.That(list.Single(e => e.Operation.Id == "side_op_solar_station_purge").Clears, Is.EqualTo(1));
        Assert.That(list.Any(e => e.City == KyotoCity.Definition), Is.False);
    }

    /// <summary>Choosing a level from the list sets the city the world resumes in, and changes nothing else in the record.</summary>
    [Test]
    public async Task ChoosingALevelSetsTheCityTheWorldResumesIn()
    {
        int session = await CreateCampaignAsync();
        await WorldStorage.TravelAsync(session, (await WorldStorage.LoadAsync(session, 3, _store))!, BeirutCity.Definition, _store);
        await WorldStorage.SelectCityForOperationAsync(session, WorldCatalog.Definition, _store);
        var home = (await WorldStorage.LoadAsync(session, 3, _store))!;
        Assert.That(home.CurrentCity, Is.Null);

        await WorldStorage.SelectCityForOperationAsync(session, BeirutCity.Definition, _store);
        var chosen = (await WorldStorage.LoadAsync(session, 3, _store))!;
        Assert.That(chosen.CurrentCity, Is.EqualTo("beirut"));
        Assert.That(chosen.Mission, Is.EqualTo(home.Mission));
        Assert.That(chosen.Operative, Is.EqualTo(home.Operative));
        Assert.That((await WorldStorage.LoadActiveAsync(session, 3, _store))!.World, Is.EqualTo(BeirutCity.Definition.Identity));

        await WorldStorage.SelectCityForOperationAsync(session, WorldCatalog.Definition, _store);
        Assert.That((await WorldStorage.LoadActiveAsync(session, 3, _store))!.World, Is.EqualTo(WorldCatalog.Identity));
    }
}
