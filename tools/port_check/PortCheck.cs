using System;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Temporary check used during the C# port: runs the GDScript and C# versions of a class side by
/// side and reports any difference. Run headless:
/// godot --headless --path . res://tools/port_check/port_check.tscn
/// It exits 0 when everything matches and writes only under user://port_check/. Delete at the end of the port.
/// </summary>
public partial class PortCheck : Node
{
    private int _failures;
    private EosBackend _epic;

    /// <summary>
    /// Runs every check, then quits with the result. With "-- --epic" it also signs in to Epic with the
    /// device id and reads (never writes) the linked accounts and the cloud save.
    /// </summary>
    public override async void _Ready()
    {
        SavesAreCompatible();
        CampaignDataMatches();
        GainsMatch();
        AchievementsMatch();
        UpgradesMatch();
        LocalesMatch();
        InputDefaultsMatch();
        GlyphsMatch();
        CloudRuleMatches();
        SignInLinksMatch();
        WorldMatches();
        ProgressionMatches();
        RuntimeDataMatches();
        await WorldSceneRuns();
        if (OS.GetCmdlineUserArgs().Contains("--epic"))
        {
            _epic = new EosBackend();
            bool connected = await _epic.ConnectAsync();
            Expect(connected, "Epic device sign-in");
            if (connected)
            {
                var linked = await _epic.LinkedProvidersAsync();
                var (ok, text) = await _epic.LoadCloudAsync();
                Expect(ok, "reading the cloud save");
                GD.Print($"PortCheck Epic: signed in, linked accounts {linked.Count}, cloud save present {text.Length > 0}.");
            }
            _epic.Shutdown();
        }
        GD.Print(_failures == 0 ? "PortCheck: all matched." : $"PortCheck: {_failures} failed.");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    /// <summary>Runs Epic callbacks while the optional live check waits.</summary>
    public override void _Process(double delta) => _epic?.Tick();

    /// <summary>The cloud sync decision must be the same for every mix of hashes.</summary>
    private void CloudRuleMatches()
    {
        var old = Old("scripts/managers/cloud_sync.gd");
        string[] hashes = { "", "a", "b", "c" };
        foreach (string local in hashes)
            foreach (string cloud in hashes)
                foreach (string agreed in hashes)
                    foreach (bool empty in new[] { false, true })
                        Expect(old.Call("decide", local, cloud, agreed, empty).AsInt32()
                            == (int)CloudSync.Decide(local, cloud, agreed, empty), $"cloud rule {local}/{cloud}/{agreed}/{empty}");
    }

    /// <summary>Sign-in addresses, challenges and redirect parsing must be the same.</summary>
    private void SignInLinksMatch()
    {
        var old = Old("scripts/managers/oauth_sign_in.gd");
        foreach (string provider in new[] { "google", "amazon", "email" })
            Expect(old.Call("authorize_url", provider, "id a&b", "st/1", "verifier~1", "https://example.test").AsString()
                == OAuthSignIn.AuthorizeUrl(provider, "id a&b", "st/1", "verifier~1", "https://example.test"), "authorize url " + provider);
        Expect(old.Call("details_url", "https://example.test", "s", "v", "t t").AsString()
            == OAuthSignIn.DetailsUrl("https://example.test", "s", "v", "t t"), "details url");
        foreach (string request in new[]
        {
            "GET /?code=a%2Fb&state=s HTTP/1.1\r\n", "GET /?state=s&error=denied HTTP/1.1\r\n", "GET /?state=s HTTP/1.1",
            "GET /?code=x&state=other HTTP/1.1", "POST /?code=x&state=s HTTP/1.1", "GET /favicon.ico HTTP/1.1", "",
        })
        {
            var was = old.Call("parse_redirect", request, "s").AsGodotDictionary();
            var now = OAuthSignIn.ParseRedirect(request, "s");
            Expect(was.Count == now.Count && now.All(pair => was.ContainsKey(pair.Key) && was[pair.Key].AsString() == pair.Value),
                "redirect " + request);
        }
    }

    /// <summary>Prints and counts one failed expectation.</summary>
    private void Expect(bool condition, string what)
    {
        if (condition)
            return;
        _failures++;
        GD.PrintErr("PortCheck failed: " + what);
    }

    /// <summary>Loads a GDScript class so its static and instance members can be called.</summary>
    private static GDScript Old(string path) => GD.Load<GDScript>("res://" + path);

    /// <summary>The mission list, name aliases and starting squads must be the same.</summary>
    private void CampaignDataMatches()
    {
        var catalog = Old("scripts/managers/level_catalog.gd");
        var entries = catalog.Call("all").AsGodotArray();
        Expect(entries.Count == LevelCatalog.Count, "mission count");
        foreach (Variant item in entries)
        {
            var old = item.AsGodotDictionary();
            var now = LevelCatalog.GetEntry(old["number"].AsInt32());
            Expect(old["title"].AsString() == now.Title && old["scene_path"].AsString() == now.ScenePath
                && old["grants"].AsStringArray().SequenceEqual(now.Grants)
                && old["abilities"].AsStringArray().SequenceEqual(now.Abilities), $"mission {now.Number}");
        }
        var roster = Old("scripts/managers/operative_roster.gd");
        foreach (string alias in new[] { "", "Kaito", "titan", " OCEANUS ", "maya", "zayd", "arjun", "nobody" })
            Expect(roster.Call("normalize", alias).AsString() == OperativeRoster.Normalize(alias), "alias " + alias);
        for (int level = 1; level <= 12; level++)
        {
            var old = roster.Call("for_level_start", level).AsGodotObject();
            var now = OperativeRoster.ForLevelStart(level);
            Expect(old.Call("available").AsStringArray().SequenceEqual(now.Available()), $"squad at mission {level}");
            Expect(old.Call("cycle", -1).AsString() == now.Cycle(-1), $"cycle at mission {level}");
        }
    }

    /// <summary>Every voice and music line must get the same gain.</summary>
    private void GainsMatch()
    {
        var table = Old("scripts/managers/gain_table.gd");
        foreach (var (path, limit) in new[] { (VoiceGain.TablePath, VoiceGain.MaxGainDb), (MusicGain.TablePath, MusicGain.MaxGainDb) })
        {
            string json = Godot.FileAccess.GetFileAsString(path);
            var old = table.Call("parse", json, limit).AsGodotDictionary();
            var now = GainTable.Parse(json, limit);
            Expect(old.Count == now.Count && now.Count > 0, path + " size");
            Expect(now.All(pair => old.ContainsKey(pair.Key) && Mathf.IsEqualApprox(old[pair.Key].AsSingle(), pair.Value)), path + " values");
        }
    }

    /// <summary>The same events must unlock the same ids and leave the same stored state.</summary>
    private void AchievementsMatch()
    {
        var old = Old("scripts/managers/achievement_rules.gd").New().AsGodotObject();
        var now = new AchievementRules();
        void Same(Variant was, System.Collections.Generic.IReadOnlyList<string> ids, string what) =>
            Expect(was.AsStringArray().SequenceEqual(ids), what);
        Same(old.Call("enemy_defeated"), now.EnemyDefeated(), "first blood");
        foreach (string boss in AchievementRules.Bosses.Append("Nobody"))
            Same(old.Call("boss_defeated", boss), now.BossDefeated(boss), "boss " + boss);
        for (int i = 0; i < 101; i++)
        {
            Same(old.Call("parry_landed"), now.ParryLanded(), "parry");
            Same(old.Call("mirage_dashed"), now.MirageDashed(), "dash");
        }
        Same(old.Call("mission_cleared", 12, true, 6, 9, 4), now.MissionCleared(12, true, 6, 9, 4), "mission");
        old.Call("add_playtime", 12.75);
        now.AddPlaytime(12.75);
        Expect(Json.Stringify(old.Call("to_dict")) == Json.Stringify(now.ToDictionary()), "achievement state");
        var reloaded = AchievementRules.FromDictionary(Json.ParseString(Json.Stringify(old.Call("to_dict"))));
        Expect(Json.Stringify(reloaded.ToDictionary()) == Json.Stringify(now.ToDictionary()), "achievement reload");
    }

    /// <summary>Every upgrade track must carry the same text and numbers.</summary>
    private void UpgradesMatch()
    {
        var defs = Old("scripts/managers/character_upgrade_defs.gd");
        foreach (string hero in OperativeRoster.RosterOrder.Append("Phoenicia").Append("Nobody"))
        {
            var old = defs.Call("get_defs", hero).AsGodotArray();
            var now = CharacterUpgradeDefs.GetDefs(hero);
            Expect(old.Count == now.Count, "track count " + hero);
            for (int i = 0; i < now.Count; i++)
            {
                var was = old[i].AsGodotObject();
                Expect(was.Get("name").AsString() == now[i].Name && was.Get("icon").AsString() == now[i].Icon
                    && was.Get("tagline").AsString() == now[i].Tagline && was.Get("stat_label").AsString() == now[i].StatLabel
                    && Mathf.IsEqualApprox(was.Get("stat_bonus_per_rank").AsSingle(), now[i].StatBonusPerRank)
                    && was.Get("rank_descriptions").AsStringArray().SequenceEqual(now[i].RankDescriptions), $"track {hero} {i}");
            }
        }
    }

    /// <summary>The language list and alias resolution must be the same.</summary>
    private void LocalesMatch()
    {
        var catalog = Old("scripts/managers/locale_catalog.gd");
        foreach (string locale in new[] { "en", "es_ES", "french", "portuguese", "pt-BR", "zh_Hans_HK", "zh_TW", "zh", "iw", "in", "ar_EG", "xx", "" }
            .Concat(LocaleCatalog.All.Select(language => language.Key)))
        {
            var was = catalog.Call("resolve", locale).AsGodotObject();
            var now = LocaleCatalog.Resolve(locale);
            Expect(was.Get("key").AsString() == now.Key && was.Get("display_name").AsString() == now.DisplayName
                && was.Get("font").AsString() == now.Font && was.Get("rtl").AsBool() == now.Rtl, "locale " + locale);
        }
    }

    /// <summary>The whole input map as text, in a stable order.</summary>
    private static string InputMapText() => string.Join("\n", InputMap.GetActions().Select(action => action.ToString()).Order()
        .Select(action => $"{action} {InputMap.ActionGetDeadzone(action):F2} "
            + string.Join(",", InputMap.ActionGetEvents(action).Select(e => $"{e.AsText()}@{e.Device}"))));

    /// <summary>Both versions must install the same actions, bindings and deadzones.</summary>
    private void InputDefaultsMatch()
    {
        var defaults = Old("scripts/input/input_action_defaults.gd");
        defaults.Call("reset");
        string was = InputMapText();
        InputActionDefaults.Reset();
        string now = InputMapText();
        Expect(was == now && now.Contains("world_defend"), "input map:\n" + was + "\n--\n" + now);
    }

    /// <summary>Controller labels, families and button images must be the same.</summary>
    private void GlyphsMatch()
    {
        var labels = Old("scripts/input/input_prompt_labels.gd");
        var glyphs = Old("scripts/input/controller_glyph_catalog.gd");
        foreach (var family in System.Enum.GetValues<PromptTypes.ControllerFamily>())
        {
            for (int code = -1; code < 22; code++)
                Expect(labels.Call("button_label", code, (int)family).AsString() == InputPromptLabels.ButtonLabel(code, family), $"button {code} {family}");
            for (int axis = 0; axis < 8; axis++)
            {
                foreach (float direction in new[] { -1.0f, 1.0f })
                    Expect(labels.Call("axis_label", axis, direction, (int)family).AsString() == InputPromptLabels.AxisLabel((JoyAxis)axis, direction, family), $"axis {axis} {direction} {family}");
            }
        }
        foreach (var set in System.Enum.GetValues<PromptTypes.GlyphSet>())
        {
            for (int code = 0; code < 16; code++)
            {
                foreach (var kind in new[] { PromptTypes.InputKind.ControllerButton, PromptTypes.InputKind.ControllerAxis })
                    Expect(glyphs.Call("path", (int)set, (int)kind, code, -1.0f).AsString() == ControllerGlyphCatalog.Path(set, kind, code, -1.0f), $"glyph {set} {kind} {code}");
            }
        }
        foreach (string name in new[] { "", "Xbox 360 Controller", "Xbox One S", "Xbox Series X", "DualSense", "Nintendo Switch Pro", "Generic Series Pad", "XInput Gamepad" })
        {
            foreach (var (vendor, product) in new[] { (0, 0), (0x045E, 0x028E), (0x045E, 0x9999), (0x054C, 1), (0x057E, 1) })
                Expect(glyphs.Call("detect", name, vendor, product).AsInt32() == (int)ControllerGlyphCatalog.Detect(name, vendor, product), $"detect {name} {vendor} {product}");
        }
        foreach (string id in new[] { "1118", "1118.0", "0x045E", "abc", "-5", "" })
            Expect(glyphs.Call("parse_id", id).AsInt32() == ControllerGlyphCatalog.ParseId(id), "id " + id);
    }

    /// <summary>A save written by either version must load in the other, with identical text.</summary>
    private void SavesAreCompatible()
    {
        string path = ProjectSettings.GlobalizePath("user://port_check/saves.json");
        foreach (string suffix in new[] { "", ".bak", ".corrupt" })
            DirAccess.RemoveAbsolute(path + suffix);
        var script = GD.Load<GDScript>("res://scripts/managers/local_save_store.gd");
        var oldStore = script.New(path).AsGodotObject();
        oldStore.Call("create_slot", "Cyber Shogun");
        oldStore.Call("create_slot", "Oceanus \"tide\" é ⚔️");
        oldStore.Call("put_account_doc", "settings", "{\"volume\":0.5,\"lang\":\"ja\"}");
        string written = oldStore.Call("export_data").AsString();

        var newStore = new LocalSaveStore(path, message => Expect(false, message));
        Expect(newStore.ExportData() == written, "C# export differs from the GDScript save:\n" + written + "\n" + newStore.ExportData());

        var commit = new SaveStore.SlotCommit(0)
        {
            Token = "t1", ReceiptKind = "k", ReceiptJson = "{\"a\":1,\"b\":2}", ScoreAdd = 50, LevelAtLeast = 3,
        };
        commit.Docs.Add(new SaveStore.SlotDocWrite("world", "{\"x\":1.5}", 2));
        Expect(newStore.Commit(1, commit).Outcome == SaveStore.CommitOutcome.Committed, "commit");
        commit.ReceiptJson = "{ \"b\": 2, \"a\": 1 }";
        Expect(newStore.Commit(1, commit).Outcome == SaveStore.CommitOutcome.AlreadyCommitted, "retried commit");
        var reopened = script.New(path).AsGodotObject();
        Expect(reopened.Call("export_data").AsString() == newStore.ExportData(), "GDScript reads the C# save differently");
        Expect(FileAccess.GetFileAsString(path).Contains("\"hmac\""), "signed file");
        Expect(LocalSaveStore.SignData(written) == script.Call("sign_data", written).AsString(), "signature");
    }
}
