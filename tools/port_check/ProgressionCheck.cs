using System.Linq;
using Godot;

namespace Wardline;

public partial class PortCheck
{
    /// <summary>
    /// The same quests, operations, purchases, travel and mission settlements must leave the same
    /// documents in a save slot, and return the same statuses, in both languages.
    /// </summary>
    private void ProgressionMatches()
    {
        var oldStore = Old("scripts/managers/in_memory_save_store.gd").New().AsGodotObject();
        var store = new InMemorySaveStore();
        int oldId = oldStore.Call("create_slot", OperativeRoster.Starter).AsGodotObject().Get("id").AsInt32();
        int id = store.CreateSlot(OperativeRoster.Starter).Id;
        var transactions = Old("scripts/world/world_transaction_service.gd");
        var storage = Old("scripts/world/world_storage.gd");
        var settlement = Old("scripts/managers/campaign_settlement.gd");
        var registry = Old("scripts/world/city_registry.gd");
        Variant none = default;
        int step = 0, tokens = 0;

        string Token() => $"00000000-0000-0000-0000-{++tokens:d12}";
        void SameDocs(string what)
        {
            var old = oldStore.Call("get_slot", oldId).AsGodotObject();
            var now = store.GetSlot(id);
            var docs = old.Get("docs").AsGodotDictionary();
            Expect(docs.Count == now.Docs.Count, $"{what}: document count {docs.Count}/{now.Docs.Count}");
            foreach (var (key, doc) in now.Docs)
            {
                string was = docs.ContainsKey(key) ? docs[key].AsGodotObject().Get("json").AsString() : "(missing)";
                Expect(was == doc.Json, $"{what}: {key}\n old {was}\n new {doc.Json}");
            }
            var slot = old.Get("slot").AsGodotObject();
            Expect(slot.Get("current_level").AsInt32() == now.Slot.CurrentLevel
                && slot.Get("total_score").AsInt32() == now.Slot.TotalScore
                && slot.Get("character").AsString() == now.Slot.Character, what + ": slot row");
        }
        void SameReceipt(Variant was, TransactionReceipt now, string what)
        {
            var old = was.AsGodotObject();
            Expect(old.Get("status").AsInt32() == (int)now.Status && old.Get("details").AsString() == now.Details,
                $"{what}: {old.Get("details")} / {now.Details}");
        }

        for (int mission = 1; mission <= 3; mission++)
        {
            string token = Token();
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var was = settlement.Call("save", oldId, mission, 100 * mission, token, oldStore, "Cyber Shogun").AsGodotObject();
                var now = CampaignSettlement.Save(id, mission, 100 * mission, token, store, "Cyber Shogun");
                Expect(was.Get("status").AsInt32() == (int)now.Status && was.Get("total_score").AsInt32() == now.TotalScore, "settlement status");
                SameDocs($"mission {mission} try {attempt}");
            }
        }

        foreach (WorldDefinition city in CityRegistry.All)
        {
            var oldCity = registry.Call("by_id", city.Id);
            if (city == WorldCatalog.Definition)
                oldCity = Old("scripts/world/world_catalog.gd").Call("definition");
            var departing = WorldStorage.LoadActive(id, 4, store);
            var oldDeparting = storage.Call("load_active", oldId, 4, oldStore);
            var moved = WorldStorage.Travel(id, departing, city, store);
            var oldMoved = storage.Call("travel", oldId, oldDeparting, oldCity, oldStore).AsGodotDictionary();
            Expect(oldMoved["error"].AsString() == moved.Error, "travel to " + city.Id + ": " + moved.Error);
            SameDocs("travel " + city.Id);
            foreach (QuestDefinition quest in city.Content.Quests.Take(3))
            {
                string choice = quest.BranchChoices.Count > 0 ? quest.BranchChoices[0].ChoiceId : null;
                string token = Token();
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    SameReceipt(transactions.Call("complete_quest", oldId, quest.Id, choice == null ? none : choice, token, oldStore),
                        WorldTransactionService.CompleteQuest(id, quest.Id, choice, token, store), "quest " + quest.Id);
                    SameDocs("quest " + quest.Id);
                    step++;
                }
            }
            foreach (SideOperationDefinition operation in city.Content.Operations.Take(1))
            {
                for (int clear = 0; clear < 7; clear++)
                {
                    string token = Token();
                    SameReceipt(transactions.Call("complete_operation", oldId, operation.Id, token, "", oldStore),
                        WorldTransactionService.CompleteOperation(id, operation.Id, token, "", store), "operation " + operation.Id);
                    SameDocs("operation " + operation.Id);
                    step++;
                }
            }
        }
        foreach (var (type, item) in CampaignProgressionState.ModuleCatalog.Select(m => ("module", m.Id))
            .Concat(CampaignProgressionState.GadgetCatalog.Select(g => ("gadget", g.Id))))
        {
            string token = Token();
            SameReceipt(transactions.Call("purchase_item", oldId, type, item, token, oldStore),
                WorldTransactionService.PurchaseItem(id, type, item, token, store), "buy " + item);
            SameDocs("buy " + item);
        }

        var state = CampaignProgressionState.FromSnapshot(store.GetSlot(id));
        var oldState = Old("scripts/world/campaign_progression_state.gd")
            .Call("from_snapshot", oldStore.Call("get_slot", oldId)).AsGodotObject();
        foreach (string operative in OperativeRoster.RosterOrder)
        {
            HeroProgression hero = state.GetHero(operative);
            var oldHero = oldState.Call("get_hero", operative).AsGodotObject();
            hero.Level = 7;
            oldHero.Set("level", 7);
            hero.UpgradeRanks = new[] { 3, 5, 2 };
            oldHero.Set("upgrade_ranks", new Godot.Collections.Array<int> { 3, 5, 2 });
            hero.Loadout.ModuleSlot1 = "mod_hull_reinforce";
            oldHero.Get("loadout").AsGodotObject().Set("module_slot_1", "mod_hull_reinforce");
            var was = oldState.Call("get_effective_modifiers", operative).AsGodotObject();
            var now = state.GetEffectiveModifiers(operative);
            Expect(Mathf.IsEqualApprox(was.Get("health_bonus_pct").AsDouble(), now.HealthBonusPct)
                && Mathf.IsEqualApprox(was.Get("shield_bonus_pct").AsDouble(), now.ShieldBonusPct)
                && Mathf.IsEqualApprox(was.Get("damage_bonus_pct").AsDouble(), now.DamageBonusPct)
                && Mathf.IsEqualApprox(was.Get("cooldown_reduction_pct").AsDouble(), now.CooldownReductionPct), "modifiers " + operative);
        }
        GD.Print($"PortCheck progression: {tokens} actions compared ({step} quest and operation calls).");
    }
}
