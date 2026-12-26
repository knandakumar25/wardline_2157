using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using static Wardline.SaveStore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace AxiomForce.Tests;

/// <summary>
/// World actions (quests, purchases, settlement) on an account save slot (2026-11-18), against
/// <see cref="InMemorySaveStore"/>: all-or-nothing commits and action-token receipts.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WorldTransactionTests
{
    private InMemorySaveStore _store = null!;

    /// <summary>A fresh store per test.</summary>
    [GdUnit4.BeforeTest]
    public void Configure() { AccountDocs.Clear(); _store = new InMemorySaveStore(); }

    private int CreateCampaign() => (_store.CreateSlot("world-tx-fixture")).Id;

    /// <summary>The slot's progression as stored.</summary>
    private CampaignProgressionState Progression(int session) =>
        CampaignProgressionState.FromSnapshot((_store.GetSlot(session))!);

    /// <summary>A damaged world record is refused, not replaced by defaults that would erase the campaign.</summary>
    [GdUnit4.TestCase]
    public void QuestCompletionRefusesToOverwriteDamagedWorldSave()
    {
        int session = CreateCampaign();
        var damaged = WorldSave.AfterMission(1).With(s => { s.Position = new WorldPoint(-5000, -5000); });
        _store.Commit(session, new SlotCommit(0) { Docs = [.. new[] { new SlotDocWrite("world", Godot.Json.Stringify(damaged.ToJsonDictionary())) }] });
        var receipt = WorldTransactionService.CompleteQuest(session, "quest_ok_01", null, Guid.NewGuid().ToString(), _store);
        Assert.That(receipt.Status, Is.EqualTo(TransactionStatus.DatabaseError));
        var stored = WorldSave.FromJson(Godot.Json.ParseString((_store.GetSlot(session))!.Json("world")!));
        Assert.That(stored!.Position, Is.EqualTo(damaged.Position));
    }

    /// <summary>A second completion with a new token, as after a restart, must not pay twice.</summary>
    [GdUnit4.TestCase]
    public void QuestRewardsCannotBeEarnedTwiceWithNewTokens()
    {
        int session = CreateCampaign();
        var first = WorldTransactionService.CompleteQuest(session, "quest_ok_01", null, Guid.NewGuid().ToString(), _store);
        var second = WorldTransactionService.CompleteQuest(session, "quest_ok_01", null, Guid.NewGuid().ToString(), _store);
        Assert.That(first.Status, Is.EqualTo(TransactionStatus.Success));
        Assert.That(second.Status, Is.EqualTo(TransactionStatus.AlreadyCommitted));
        Assert.That((Progression(session)).CityCredits,
            Is.EqualTo(WorldContentCatalog.Quests.Single(q => q.Id == "quest_ok_01").Reward.CityCredits + new CampaignProgressionState().CityCredits));
    }

    /// <summary>The service enforces the quest chain and rejects branches the quest doesn't offer.</summary>
    [GdUnit4.TestCase]
    public void QuestCompletionEnforcesPrerequisitesAndBranches()
    {
        int session = CreateCampaign();
        var blocked = WorldTransactionService.CompleteQuest(session, "quest_ok_02", null, Guid.NewGuid().ToString(), _store);
        var badBranch = WorldTransactionService.CompleteQuest(session, "quest_ok_01", "not_a_choice", Guid.NewGuid().ToString(), _store);
        Assert.That(blocked.Status, Is.EqualTo(TransactionStatus.PrerequisitesNotMet));
        Assert.That(badBranch.Status, Is.EqualTo(TransactionStatus.InvalidOperation));
    }

    /// <summary>Finishing a mission moves the player without erasing quests, choices or the clock.</summary>
    [GdUnit4.TestCase]
    public void MissionSettlementKeepsQuestProgress()
    {
        int session = CreateCampaign();
        var before = WorldSave.AfterMission(1).With(s => { s.ActiveQuests = new() { ["quest_ok_02"] = 1 }; s.DistrictChoices = new() { [5] = "choice_artisan_guild" }; s.WorldTimeMinutes = 12; });
        WorldStorage.SaveRecord(session, before.WithQuestCompleted("quest_ok_01", null), _store);
        CampaignSettlement.Save(session, 2, 10, Guid.NewGuid().ToString(), _store, "Cyber Shogun");
        var after = WorldStorage.LoadRecord(session, 3, _store);
        Assert.That(after!.CompletedQuests.ContainsKey("quest_ok_01"), Is.True);
        Assert.That(after.ActiveQuests["quest_ok_02"].AsInt32(), Is.EqualTo(1));
        Assert.That(after.DistrictChoices[5].AsString(), Is.EqualTo("choice_artisan_guild"));
        Assert.That(after.WorldTimeMinutes, Is.EqualTo(12));
        Assert.That(after.Position, Is.EqualTo(WorldSave.AfterMission(2).Position));
    }

    /// <summary>Quest completion commits rewards and receipt together; retrying the same token adds nothing.</summary>
    [GdUnit4.TestCase]
    public void QuestCompletionIsAtomicAndIdempotent()
    {
        int session = CreateCampaign();
        string token = Guid.NewGuid().ToString();
        var receipt1 = WorldTransactionService.CompleteQuest(session, "quest_ok_01", null, token, _store);
        Assert.That(receipt1.Status, Is.EqualTo(TransactionStatus.Success));
        var prog = Progression(session);
        Assert.That(prog.GlobalSparksBank, Is.EqualTo(350), "Starter 250 + 100 reward = 350");
        Assert.That(prog.CityCredits, Is.EqualTo(650), "Starter 500 + 150 reward = 650");

        var receipt2 = WorldTransactionService.CompleteQuest(session, "quest_ok_01", null, token, _store);
        Assert.That(receipt2.Status, Is.EqualTo(TransactionStatus.AlreadyCommitted));
        prog = Progression(session);
        Assert.That(prog.GlobalSparksBank, Is.EqualTo(350), "Sparks must not duplicate on retry.");
        Assert.That(prog.CityCredits, Is.EqualTo(650), "Credits must not duplicate on retry.");
    }

    /// <summary>Purchases charge the catalog price (never a caller's number), unlock the item and enforce the balance.</summary>
    [GdUnit4.TestCase]
    public void PurchaseItemDeductsCreditsAndEnforcesBalance()
    {
        int session = CreateCampaign();
        Assert.That(WorldTransactionService.ItemPrice("module", "mod_kinetic_coil"), Is.EqualTo(200));
        string token1 = Guid.NewGuid().ToString();
        var receipt1 = WorldTransactionService.PurchaseItem(session, "module", "mod_kinetic_coil", token1, _store);
        Assert.That(receipt1.Status, Is.EqualTo(TransactionStatus.Success));
        var prog = Progression(session);
        Assert.That(prog.CityCredits, Is.EqualTo(300), "500 - 200 = 300");
        Assert.That(prog.UnlockedModules.ContainsKey("mod_kinetic_coil"), Is.True);
        Assert.That((WorldTransactionService.PurchaseItem(session, "module", "mod_kinetic_coil", token1, _store)).Status,
            Is.EqualTo(TransactionStatus.AlreadyCommitted), "a retried purchase is not charged twice");

        // 300 credits left: the 150 smoke screen is affordable, leaving 150, so a 300 module is not.
        Assert.That((WorldTransactionService.PurchaseItem(session, "gadget", "gadget_smoke_screen", Guid.NewGuid().ToString(), _store)).Status, Is.EqualTo(TransactionStatus.Success));
        var poor = WorldTransactionService.PurchaseItem(session, "module", "mod_civic_nanobound", Guid.NewGuid().ToString(), _store);
        Assert.That(poor.Status, Is.EqualTo(TransactionStatus.InsufficientFunds));
        Assert.That((WorldTransactionService.PurchaseItem(session, "module", "mod_not_in_catalog", Guid.NewGuid().ToString(), _store)).Status,
            Is.EqualTo(TransactionStatus.InvalidOperation), "unknown items have no price and cannot be bought");
    }
}
