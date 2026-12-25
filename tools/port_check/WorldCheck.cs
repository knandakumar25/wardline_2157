using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace Wardline;

/// <summary>The open-world part of <see cref="PortCheck"/>.</summary>
public partial class PortCheck
{
    private int _compared;

    /// <summary>Compares a C# value with its GDScript original field by field.</summary>
    private void Same(object now, Variant old, string path)
    {
        _compared++;
        switch (now)
        {
            case null: Expect(old.VariantType == Variant.Type.Nil, path + " should be null"); return;
            case string text: Expect(old.VariantType == Variant.Type.String && old.AsString() == text, $"{path}: '{text}' was '{old}'"); return;
            case bool flag: Expect(old.AsBool() == flag, path); return;
            case int or long or Enum: Expect(old.AsInt64() == Convert.ToInt64(now), $"{path}: {now} was {old}"); return;
            case double number: Expect(Math.Abs(old.AsDouble() - number) < 1e-9, $"{path}: {number} was {old}"); return;
        }
        if (now is IReadOnlyDictionary<string, Conversation> talks)
        {
            var was = old.AsGodotDictionary();
            Expect(was.Count == talks.Count, path + " count");
            foreach (var (key, talk) in talks)
                Same(talk, was.TryGetValue(key, out Variant value) ? value : default, $"{path}[{key}]");
            return;
        }
        if (now is IReadOnlySet<string> or IReadOnlySet<int>)
        {
            var was = old.AsGodotDictionary().Keys.Select(k => k.ToString()).ToHashSet();
            Expect(was.SetEquals(((IEnumerable)now).Cast<object>().Select(o => o.ToString())), path + " members");
            return;
        }
        if (now is IEnumerable list)
        {
            var items = list.Cast<object>().ToList();
            var was = old.AsGodotArray();
            Expect(was.Count == items.Count, $"{path}: {items.Count} items, was {was.Count}");
            for (int i = 0; i < Math.Min(items.Count, was.Count); i++)
                Same(items[i], was[i], $"{path}[{i}]");
            return;
        }
        GodotObject source = old.AsGodotObject();
        if (source == null)
        {
            Expect(false, path + " missing");
            return;
        }
        foreach (var property in now.GetType().GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (property.Name is "PropKind" or "HasCoast")
                continue;
            string name = Regex.Replace(property.Name, "(?<!^)(?=[A-Z])", "_").ToLowerInvariant();
            Variant value = property.Name is "Content" or "ClearAreas" ? source.Call(name) : source.Get(name);
            Same(property.GetValue(now), value, $"{path}.{name}");
        }
    }

    /// <summary>Cities, catalogs, terrain rules, quest rules and the world save must match.</summary>
    private void WorldMatches()
    {
        var registry = Old("scripts/world/city_registry.gd");
        var cities = registry.Call("all").AsGodotArray();
        Expect(cities.Count == CityRegistry.All.Count, "city count");
        var random = new Random(7);
        // C# cannot call a GDScript lambda, so the prop rule is called from GDScript.
        var helper = new GDScript { SourceCode = "static func prop(d, r, u, h):\n\treturn d.prop_kind.call(r, u, h)\n" };
        helper.Reload();
        for (int c = 0; c < Math.Min(cities.Count, CityRegistry.All.Count); c++)
        {
            WorldDefinition now = CityRegistry.All[c];
            GodotObject old = cities[c].AsGodotObject();
            Same(now, cities[c], now.Id);
            foreach (Region region in now.Regions)
                foreach (long hash in new long[] { 0, 255, 256, 12345, 999999, 2147483000 })
                    Expect(helper.Call("prop", cities[c], region.Id, now.UrbanRegionIds.Contains(region.Id), hash).AsInt32()
                        == now.PropKind(region.Id, now.UrbanRegionIds.Contains(region.Id), hash), $"{now.Id} prop {region.Id}/{hash}");
            var oldPoint = Old("scripts/world/world_point.gd");
            for (int i = 0; i < 600; i++)
            {
                // Half the samples sit near the road grid so both sides of each rule are hit.
                double x = random.NextDouble() * now.Size, y = random.NextDouble() * now.Size;
                if (i % 2 == 0)
                    x = Math.Round(x / 8000) * 8000 + 4000 + random.NextDouble() * 20 - 10;
                var p = new WorldPoint(x, y);
                Variant was = oldPoint.New(x, y, 0);
                Expect(old.Call("water", was).AsBool() == now.Water(p) && old.Call("route", was).AsBool() == now.Route(p)
                    && old.Call("in_bounds", was).AsBool() == now.InBounds(p) && old.Call("urban", was).AsBool() == now.Urban(p), $"{now.Id} terrain {x},{y}");
                Same(now.NearestStation(p), old.Call("nearest_station", was), now.Id + " nearest station");
            }
        }

        var content = Old("scripts/world/world_content_catalog.gd");
        Same(WorldContentCatalog.Vehicles, content.Call("vehicles"), "vehicles");
        Same(WorldContentCatalog.Interiors, content.Call("interiors"), "interiors");
        Same(WorldContentCatalog.Residents, content.Call("residents"), "residents");
        Same(WorldContentCatalog.Pockets, content.Call("pockets"), "pockets");
        Same(WorldContentCatalog.Quests, content.Call("quests"), "quests");
        Same(WorldContentCatalog.Challenges, content.Call("challenges"), "challenges");
        Same(WorldContentCatalog.SideOperations, content.Call("side_operations"), "side operations");
        var dialogue = Old("scripts/world/world_dialogue_catalog.gd");
        foreach (QuestObjective objective in CityRegistry.All.SelectMany(city => city.Content.Quests).SelectMany(q => q.Objectives))
        {
            var oldObjective = cities.SelectMany(city => city.AsGodotObject().Call("content").AsGodotObject().Get("quests").AsGodotArray())
                .SelectMany(q => q.AsGodotObject().Get("objectives").AsGodotArray())
                .First(o => o.AsGodotObject().Get("id").AsString() == objective.Id);
            Same(WorldDialogueCatalog.ForObjective(objective), dialogue.Call("for_objective", oldObjective), "talk " + objective.Id);
        }
        WorldRulesMatch();
    }

    /// <summary>Save records and quest decisions through a playthrough of every city.</summary>
    private void WorldRulesMatch()
    {
        var oldSave = Old("scripts/world/world_save.gd");
        var rules = Old("scripts/world/world_quest_rules.gd");
        var recruited = Callable.From((string name) => name != "Aura Phoenicia");
        Func<string, bool> isRecruited = name => name != "Aura Phoenicia";
        void SameJson(WorldSave now, GodotObject was, string what) =>
            Expect(Json.Stringify(now.ToJsonDictionary()) == Json.Stringify(was.Call("to_json_dict")),
                $"{what}: {Json.Stringify(now.ToJsonDictionary())} was {Json.Stringify(was.Call("to_json_dict"))}");

        for (int mission = 1; mission <= 12; mission++)
            SameJson(WorldSave.AfterMission(mission, "kaito"), oldSave.Call("after_mission", mission, "kaito").AsGodotObject(), "after mission " + mission);

        foreach (WorldDefinition city in CityRegistry.All)
        {
            GodotObject oldCity = Old("scripts/world/city_registry.gd").Call("by_id", city.Id).AsGodotObject();
            WorldSave now = WorldSave.ArrivalIn(city, 12, "Cyber Shogun");
            GodotObject was = oldSave.Call("arrival_in", oldCity, 12, "Cyber Shogun").AsGodotObject();
            Expect(now.Valid() == was.Call("valid").AsBool() && now.Valid(), city.Id + " arrival valid");
            for (int step = 0; step < 6; step++)
            {
                QuestAction action = WorldQuestRules.Tracked(now, "", 13, isRecruited);
                GodotObject oldAction = rules.Call("tracked", was, "", 13, recruited).AsGodotObject();
                Expect((action == null) == (oldAction == null)
                    && (action == null || action.Objective.Id == oldAction.Get("objective").AsGodotObject().Get("id").AsString()), $"{city.Id} tracked {step}");
                if (action == null)
                    break;
                WorldPoint at = WorldQuestRules.ObjectivePoint(action.Objective, true);
                Same(at, rules.Call("objective_point", oldAction.Get("objective"), true), city.Id + " objective point");
                string choice = action.Quest.BranchChoices.Count > 0 ? action.Quest.BranchChoices[0].ChoiceId : null;
                now = now.WithQuestCompleted(action.Quest.Id, choice);
                was = was.Call("with_quest_completed", action.Quest.Id, choice == null ? default : Variant.From(choice)).AsGodotObject();
                SameJson(now, was, $"{city.Id} step {step}");
                // A round trip through the save text must keep the record.
                WorldSave reread = WorldSave.FromJson(Json.ParseString(Json.Stringify(now.ToJsonDictionary())));
                Expect(reread != null && reread.ValueEquals(now), city.Id + " round trip");
                SameJson(reread, oldSave.Call("from_json_dict", Json.ParseString(Json.Stringify(was.Call("to_json_dict")))).AsGodotObject(), city.Id + " reread");
            }
        }
        GD.Print($"PortCheck world: {_compared} values compared.");
    }
}
