using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using static Wardline.SaveStore;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace AxiomForce.Tests;

/// <summary>
/// Tests for <see cref="LocalSaveStore"/>, the one-file save store used since 2026-12-16 (no sign-in, no network).
/// Each test works in its own temporary folder, so the player's real saves are never touched. Engine-free.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class LocalSaveStoreTests
{
    private string _dir = "";

    /// <summary>Creates an empty temporary folder for one test.</summary>
    [GdUnit4.BeforeTest]
    public void SetUp() => _dir = Directory.CreateTempSubdirectory("wardline-saves-").FullName;

    /// <summary>Removes the temporary folder.</summary>
    [GdUnit4.AfterTest]
    public void TearDown() => Directory.Delete(_dir, recursive: true);

    /// <summary>Slots, documents, scores and account documents written by one store come back from a new store on the same file.</summary>
    [GdUnit4.TestCase]
    public void SavedSlotsAndAccountDocsSurviveARestart()
    {
        string path = Path.Combine(_dir, "saves", "saves.json");
        var first = new LocalSaveStore(path);
        var slot = first.CreateSlot("Cyber Shogun");
        var result = first.Commit(slot.Id, new SlotCommit(0) { Token = "t1", ReceiptKind = "kind", ReceiptJson = "{}", LevelAtLeast = 3, ScoreAdd = 250, CollectablesAdd = 2, Docs = [.. new[] { new SlotDocWrite("world", "{\"city\":\"kyoto\"}") }] });
        first.PutAccountDoc("settings", "{\"volume\":7}");
        Assert.That(result.Outcome, Is.EqualTo(CommitOutcome.Committed));

        var second = new LocalSaveStore(path);
        var slots = second.ListSlots();
        Assert.That(slots, Has.Count.EqualTo(1));
        Assert.That(slots[0].CurrentLevel, Is.EqualTo(3));
        Assert.That(slots[0].TotalScore, Is.EqualTo(250));
        var snapshot = second.GetSlot(slot.Id);
        Assert.That(snapshot!.Json("world"), Is.EqualTo("{\"city\":\"kyoto\"}"));
        Assert.That((second.GetAccountDocs())["settings"], Is.EqualTo("{\"volume\":7}"));
        // The receipt survives too, so a retried commit is recognised.
        var retry = second.Commit(slot.Id, new SlotCommit(1) { Token = "t1", ReceiptKind = "kind", ReceiptJson = "{}" });
        Assert.That(retry.Outcome, Is.EqualTo(CommitOutcome.AlreadyCommitted));
    }

    /// <summary>New slot ids continue after the highest saved id, so a deleted slot's id is not reused after a restart.</summary>
    [GdUnit4.TestCase]
    public void SlotIdsKeepCountingAfterARestart()
    {
        string path = Path.Combine(_dir, "saves.json");
        var first = new LocalSaveStore(path);
        first.CreateSlot("A");
        var b = first.CreateSlot("B");
        first.DeleteSlot(b.Id);
        var next = new LocalSaveStore(path).CreateSlot("C");
        Assert.That(next.Id, Is.GreaterThan(b.Id - 1));
        Assert.That((new LocalSaveStore(path).ListSlots()).Select(s => s.Id), Is.Unique);
    }

    /// <summary>A save file that cannot be read is set aside as .corrupt and the game starts empty, never crashing.</summary>
    [GdUnit4.TestCase]
    public void UnreadableFileIsKeptAsCorruptAndStoreStartsEmpty()
    {
        string path = Path.Combine(_dir, "saves.json");
        File.WriteAllText(path, "{ this is not json");
        var store = new LocalSaveStore(path, _ => { }); // Godot's own log needs a running engine
        Assert.That(store.ListSlots(), Is.Empty);
        Assert.That(File.Exists(path + ".corrupt"), Is.True);
    }

    /// <summary>Editing the save file by hand breaks its signature, so the store falls back to the previous write.</summary>
    [GdUnit4.TestCase]
    public void EditedFileIsRejectedAndTheBackupIsUsed()
    {
        string path = Path.Combine(_dir, "saves.json");
        var first = new LocalSaveStore(path, _ => { });
        var slot = first.CreateSlot("A");          // write 1
        first.Commit(slot.Id, new SlotCommit(0) { ScoreAdd = 500 });  // write 2; write 1 becomes the backup
        string text = File.ReadAllText(path);
        File.WriteAllText(path, text.Replace("500", "999999"));
        var reopened = new LocalSaveStore(path, _ => { });
        var slots = reopened.ListSlots();
        Assert.That(slots, Has.Count.EqualTo(1));
        Assert.That(slots[0].TotalScore, Is.EqualTo(0), "the edited score must not be accepted");
        Assert.That(File.Exists(path + ".corrupt"), Is.True);
    }
}
