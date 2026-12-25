using System;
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
