using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Wardline;

public partial class PortCheck
{
    /// <summary>Chunk generation, stream order, profiles, mastery scoring and touch layouts must match.</summary>
    private void RuntimeDataMatches()
    {
        var generation = Old("scripts/world/world_generation.gd");
        var stream = Old("scripts/world/world_stream.gd");
        var helper = new GDScript
        {
            SourceCode = "static func city(id):\n\tfor c in load(\"res://scripts/world/city_registry.gd\").all():\n\t\tif c.id == id:\n\t\t\treturn c\n\treturn null\n",
        };
        helper.Reload();
        var random = new System.Random(11);
        int chunks = 0;
        foreach (WorldDefinition city in CityRegistry.All)
        {
            Variant oldCity = helper.Call("city", city.Id);
            for (int i = 0; i < 40; i++)
            {
                // Station, landmark and random chunks, so the protected areas are exercised too.
                Vector3I address = i < 10 ? city.Landmarks[i % city.Landmarks.Count].Position.Chunk()
                    : i < 20 ? city.Stations[i % city.Stations.Count].Position.Chunk()
                    : new Vector3I(random.Next(-1, city.Size / 128 + 1), random.Next(-1, city.Size / 128 + 1), 0);
                if (i == 39 && city.Elevators.Count > 0)
                    address = city.Elevators[0].WithLayer(1).Chunk();
                var was = generation.Call("generate", address, oldCity).AsGodotObject();
                WorldChunkData now = WorldGeneration.Generate(address, city);
                var props = was.Get("props").AsGodotArray();
                Expect(was.Get("terrain").AsByteArray().SequenceEqual(now.Terrain) && props.Count == now.Props.Count
                    && props.Select(p => p.AsGodotObject()).Zip(now.Props).All(pair =>
                        pair.First.Get("x").AsDouble() == pair.Second.X && pair.First.Get("y").AsDouble() == pair.Second.Y
                        && pair.First.Get("kind").AsInt32() == pair.Second.Kind), $"chunk {city.Id} {address}");
                chunks++;
            }
        }
        foreach (int radius in new[] { 1, 2 })
        {
            var was = stream.Call("window", new Vector3I(3, -4, 1), radius).AsGodotArray().Select(v => v.AsVector3I());
            Expect(was.SequenceEqual(WorldStream.Window(new Vector3I(3, -4, 1), radius)), "stream window " + radius);
        }

        var registry = Old("scripts/actors/operative_registry.gd");
        foreach (string name in new[] { "", "Cyber Shogun", "oceanus", "Surya Prime", "titan", "maya", "Zayd", "nobody" })
        {
            var was = registry.Call("get_profile", name).AsGodotObject();
            OperativeProfile now = OperativeRegistry.GetProfile(name);
            Expect(was.Get("id").AsString() == now.Id && was.Get("max_health").AsDouble() == now.MaxHealth
                && was.Get("max_shield").AsDouble() == now.MaxShield && was.Get("dash_speed").AsDouble() == now.DashSpeed
                && Mathf.IsEqualApprox(was.Get("damage_reduction").AsDouble(), now.DamageReduction)
                && was.Get("theme_color").AsColor().IsEqualApprox(now.ThemeColor), "profile " + name);
        }

        var endgame = Old("scripts/world/endgame_content_catalog.gd");
        foreach (var (func, ids) in new[]
        {
            ("modifiers", EndgameContentCatalog.Modifiers.Select(x => x.Id + x.Description).ToList()),
            ("reconstruction_tasks", EndgameContentCatalog.ReconstructionTasks.Select(x => x.Id + x.Description).ToList()),
            ("remnant_incidents", EndgameContentCatalog.RemnantIncidents.Select(x => x.Id + x.Name).ToList()),
            ("archive_simulations", EndgameContentCatalog.ArchiveSimulations.Select(x => x.Id + x.Description).ToList()),
        })
        {
            var was = endgame.Call(func).AsGodotArray().Select(v => v.AsGodotObject()).ToList();
            var field = func == "remnant_incidents" ? "name" : "description";
            Expect(was.Select(o => o.Get("id").AsString() + o.Get(field).AsString()).SequenceEqual(ids), "endgame " + func);
        }
        foreach (double time in new[] { 30.0, 90.0, 120.0, 200.0 })
        {
            foreach (string[] mods in new[] { new string[0], new[] { "op_mod_ironman" }, new[] { "OP_MOD_IRONMAN", "op_mod_overclocked" }, new[] { "op_mod_axiom_protocol" } })
            {
                foreach (bool damaged in new[] { false, true })
                {
                    var was = endgame.Call("evaluate_mastery", "op", time, 100.0, new Godot.Collections.Array<string>(mods).Duplicate(), damaged).AsGodotObject();
                    var now = EndgameContentCatalog.EvaluateMastery("op", time, 100.0, mods, damaged);
                    Expect(was.Get("rank").AsInt32() == (int)now.Rank && was.Get("final_score").AsInt32() == now.FinalScore
                        && was.Get("credits_awarded").AsInt32() == now.CreditsAwarded && was.Get("unlocked_cosmetic").AsString() == now.UnlockedCosmetic,
                        $"mastery {time} {mods.Length} {damaged}");
                }
            }
        }

        var layouts = Old("scripts/ui/touch/touch_layout.gd");
        foreach (string name in new[] { "platformer", "isometric", "world" })
        {
            var was = layouts.Call("by_name", name).AsGodotObject();
            TouchLayout now = TouchLayout.ByName(name);
            Expect(was.Call("actions").AsStringArray().SequenceEqual(now.Actions()), "touch layout " + name);
        }
        GD.Print($"PortCheck runtime: {chunks} chunks compared.");
    }

    /// <summary>
    /// The C# world scene, in its unsaved preview, must load, stream, fight, open the map, travel and
    /// finish a quest step without errors.
    /// </summary>
    private async Task WorldSceneRuns()
    {
        async Task Frames(int count)
        {
            for (int i = 0; i < count; i++)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        var world = new NeoKyotoWorld();
        AddChild(world);
        await Frames(120);
        Godot.Collections.Dictionary state = world.InspectionState();
        Expect(state["resident"].AsInt32() == 9 && state["moving_enabled"].AsBool() && !state["busy"].AsBool(),
            "world scene loads: " + Json.Stringify(state));
        WorldPoint at = world.PositionMetres;
        Expect(world.PreviewSpawnHostile(at.X + 2.0, at.Y), "spawn a drone");
        // Real time, so the windup and the strike happen however fast headless frames run.
        await ToSignal(GetTree().CreateTimer(2.5), SceneTreeTimer.SignalName.Timeout);
        state = world.InspectionState();
        Expect(state["alert_state"].AsString() == "Pursuit", "pursuit alert: " + Json.Stringify(state));
        Expect(state["health"].AsDouble() + 0.0 <= 100.0 && world.GetNode<ExplorationPlayer>("ExplorationPlayer").CurrentShield < 50.0,
            "the drone's strike lands: " + Json.Stringify(state));
        foreach (string action in new[] { "world_map", "world_zoom_in", "world_map" })
        {
            Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = true });
            await Frames(5);
            Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = false });
            await Frames(5);
        }
        world.PreviewPlace(at.X + 600.0, at.Y);
        await Frames(120);
        Expect(world.ResidentChunks == 9 && world.InspectionState()["live_hostiles"].AsInt32() == 0, "move across chunks");
        foreach (WorldDefinition city in CityRegistry.All.Where(c => c != WorldCatalog.Definition).Take(3))
        {
            Expect(world.PreviewTravel(city.Id), "travel to " + city.Id);
            await Frames(90);
            Expect(world.Definition == city && world.ResidentChunks == 9, "arrive in " + city.Id);
        }
        Expect(world.PreviewTravel(WorldCatalog.Definition.Id), "travel home");
        await Frames(60);
        string quest = WorldQuestRules.PlayableQuests[0].Id;
        world.PreviewCompleteQuest(quest);
        Expect(world.IsQuestComplete(quest), "quest complete in preview");
        GD.Print("PortCheck scene: " + Json.Stringify(world.InspectionState()));
        world.QueueFree();
        await Frames(5);
    }
}
