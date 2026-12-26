using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The save cases the rule tests in <c>tests/rules</c> do not already cover: files written before the port,
/// invalid world records, the operation reward curve and account progression.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class SavedFileFixtureTests
{
    private const string SaveFixture = "res://tests/fixtures/csharp_saves.json";
    private const string WorldFixture = "res://tests/fixtures/csharp_world_saves.json";

    /// <summary>A file written by the earlier C# store still loads, with its docs and receipts.</summary>
    [GdUnit4.TestCase]
    public void EarlierSaveFileStillLoads()
    {
        string folder = ProjectSettings.GlobalizePath("user://test_save_fixture");
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "saves.json");
            File.Copy(ProjectSettings.GlobalizePath(SaveFixture), path, true);
            var logged = new List<string>();
            var store = new LocalSaveStore(path, logged.Add);
            var slot = store.ListSlots().Single();
            Assert.That((slot.Character, slot.CurrentLevel, slot.TotalScore, slot.Collectables, slot.Revision),
                Is.EqualTo(("Oceanus", 3, 250, 2, 1)));
            var snapshot = store.GetSlot(slot.Id);
            Assert.That(snapshot.Json("world"), Is.EqualTo("{\"city\":\"kyoto\",\"n\":\"é\"}"));
            Assert.That(snapshot.Docs["world"].SchemaVersion, Is.EqualTo(2));
            Assert.That(store.GetAccountDocs()["settings"], Is.EqualTo("{\"volume\":7}"));
            var retry = new SaveStore.SlotCommit { ExpectRevision = 0, Token = "t1", ReceiptKind = "kind", ReceiptJson = "{}" };
            Assert.That(store.Commit(slot.Id, retry).Outcome, Is.EqualTo(SaveStore.CommitOutcome.AlreadyCommitted));
            Assert.That(logged, Is.Empty);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>World records written before the port load and round-trip.</summary>
    [GdUnit4.TestCase]
    public void EarlierWorldRecordsLoadAndRoundTrip()
    {
        var rows = Json.ParseString(Godot.FileAccess.GetFileAsString(WorldFixture)).AsGodotArray();
        var home = WorldSave.FromJson(rows[0]);
        Assert.That(home.Valid(), Is.True);
        Assert.That((home.Operative, home.Mission, home.WorldTimeMinutes), Is.EqualTo(("Oceanus", 3, 61.5)));
        Assert.That(home.CompletedQuests["quest_ok_03"].AsString(), Is.EqualTo("choice_artisan_guild"));
        Assert.That(home.DistrictChoices[5].AsString(), Is.EqualTo("choice_artisan_guild"));
        Assert.That(home.ActiveQuests["quest_cw_01"].AsInt32(), Is.EqualTo(1));
        Assert.That(home.UnlockedVehicles.ContainsKey("veh_utility_boat"), Is.True);
        Assert.That(home.FactionReputation["civic_recovery"].AsInt32(), Is.EqualTo(120));
        Assert.That(home.OperationClears["side_op_palace_vault"].AsInt32(), Is.EqualTo(2));
        Assert.That(home.Waypoint, Is.EqualTo(new WorldPoint(44100, 44200)));
        var again = WorldSave.FromJson(Json.ParseString(Json.Stringify(home.ToJsonDictionary())));
        Assert.That(Json.Stringify(again.ToJsonDictionary()), Is.EqualTo(Json.Stringify(home.ToJsonDictionary())));
        var kyoto = WorldSave.FromJson(rows[1]);
        Assert.That(kyoto.Valid() && kyoto.CompletedQuests.ContainsKey("kq_gion_01"), Is.True);
        Assert.That(kyoto.CompletedQuests["kq_gion_01"].VariantType, Is.EqualTo(Variant.Type.Nil));
    }

    /// <summary>Impossible missions, modes, positions and worlds are refused; the old city name still works.</summary>
    [GdUnit4.TestCase]
    public void InvalidRecordsAreRejected()
    {
        Action<WorldSave>[] damage = { s => s.Mission = 13, s => s.Resume = "elsewhere", s => s.Position = new WorldPoint(-5, 10), s => s.World = "atlantis-v9" };
        foreach (var break_ in damage)
        {
            var state = WorldSave.AfterMission(3);
            break_(state);
            Assert.That(state.Valid(), Is.False);
        }
        var legacy = WorldSave.AfterMission(2);
        legacy.World = WorldCatalog.LegacyIdentity;
        Assert.That(legacy.Valid(), Is.True);
        Assert.That(CityRegistry.ForIdentity(WorldCatalog.LegacyIdentity), Is.SameAs(WorldCatalog.Definition));
    }

    /// <summary>The first clear pays Sparks, five repeats pay credits, and later ones nothing.</summary>
    [GdUnit4.TestCase]
    public void OperationRewardCurve()
    {
        var operation = WorldCatalog.Definition.Content.Operations[0];
        Assert.That(WorldTransactionService.OperationReward(operation, 0), Is.EqualTo((operation.FirstClearSparks, 0)));
        Assert.That(WorldTransactionService.OperationReward(operation, 5).Credits, Is.EqualTo(operation.RepeatCredits));
        Assert.That(WorldTransactionService.OperationReward(operation, 6), Is.EqualTo((0, 0)));
        Assert.That(WorldTransactionService.ItemPrice("module", "nope"), Is.EqualTo(-1));
    }

    /// <summary>Progression survives JSON, and starts from the older account document or the defaults.</summary>
    [GdUnit4.TestCase]
    public void ProgressionRoundTripAndAccountDocument()
    {
        var progression = new CampaignProgressionState { GlobalSparksBank = 10 };
        progression.UnlockedModules["mod_kinetic_coil"] = true;
        progression.AddFactionReputation("civic_recovery", 120);
        progression.GetHero("Oceanus").Loadout.GadgetSlot1 = "gadget_smoke_screen";
        Assert.That(progression.UnlockHqAmenity("hq_squad_quarters"), Is.True);
        Assert.That(progression.UnlockHqAmenity("hq_squad_quarters"), Is.False);
        var back = CampaignProgressionState.FromDictionary(Json.ParseString(Json.Stringify(progression.ToDictionary())).AsGodotDictionary());
        Assert.That((back.GlobalSparksBank, back.CityCredits), Is.EqualTo((10, 250)));
        Assert.That(back.UnlockedModules.ContainsKey("mod_kinetic_coil"), Is.True);
        Assert.That((back.GetFactionReputation("civic_recovery"), back.GetFactionTier("civic_recovery")), Is.EqualTo((120, FactionTier.Trusted)));
        Assert.That(back.GetHero("Oceanus").Loadout.GadgetSlot1, Is.EqualTo("gadget_smoke_screen"));
        Assert.That((CampaignProgressionState.GetRequiredSparks(1), CampaignProgressionState.GetRequiredSparks(9), CampaignProgressionState.GetRequiredSparks(10)),
            Is.EqualTo((100, 1860, 0)));
        const string older = "{\"GlobalSparksBank\": 900, \"Operatives\": {\"Phoenicia\": {\"Level\": 4, \"CurrentSparks\": 7, \"SkillPoints\": 2, \"UpgradeRanks\": [1, 9, 0]}}}";
        var loaded = CampaignProgressionState.FromAccountProgression(older);
        Assert.That(loaded.GlobalSparksBank, Is.EqualTo(900));
        var hero = loaded.GetHero("Aura Phoenicia");
        Assert.That((hero.Level, hero.UpgradeRanks[1]), Is.EqualTo((4, 5)));
        Assert.That(CampaignProgressionState.FromAccountProgression("{broken").GlobalSparksBank, Is.EqualTo(250));
        Assert.That(CampaignProgressionState.FromAccountProgression("").CityCredits, Is.EqualTo(500));
    }

    /// <summary>A missing slot reports an error; a settled mission leaves the city and vehicle; some quests are never offered.</summary>
    [GdUnit4.TestCase]
    public void MissingSlotSettlementAndAvailability()
    {
        var store = new InMemorySaveStore();
        Assert.That(WorldStorage.SaveRecord(999, WorldSave.AfterMission(1), store), Is.Not.Empty);
        Assert.That(WorldStorage.SaveRecord(-1, WorldSave.AfterMission(1), store), Is.Not.Empty);
        Assert.That(WorldStorage.LoadRecord(999, 1, store), Is.Null);
        int session = store.CreateSlot("fixture").Id;
        var home = WorldSave.AfterMission(2).WithQuestCompleted("quest_ok_01", null);
        home.CurrentCity = "kyoto";
        home.ActiveVehicle = "veh_starter_bike";
        Assert.That(WorldStorage.SaveRecord(session, home, store), Is.Empty);
        var settled = WorldStorage.SettleReturn(store.GetSlot(session), 4, "Cyber Shogun");
        Assert.That((settled.Mission, settled.ActiveVehicle, settled.CurrentCity, settled.Resume), Is.EqualTo((4, "", "", "world")));
        Assert.That(settled.CompletedQuests.ContainsKey("quest_ok_01"), Is.True);
        Assert.That(WorldQuestRules.IsAvailable(CityRegistry.FindQuest("quest_dt_01"), WorldSave.AfterMission(1), 9, _ => true), Is.False);
        Assert.That((WorldQuestRules.IsDay(10.0), WorldQuestRules.IsDay(30.0)), Is.EqualTo((true, false)));
    }
}
