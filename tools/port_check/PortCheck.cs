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

    /// <summary>Runs every check, then quits with the result.</summary>
    public override void _Ready()
    {
        SavesAreCompatible();
        CampaignDataMatches();
        GainsMatch();
        AchievementsMatch();
        GD.Print(_failures == 0 ? "PortCheck: all matched." : $"PortCheck: {_failures} failed.");
        GetTree().Quit(_failures == 0 ? 0 : 1);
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
