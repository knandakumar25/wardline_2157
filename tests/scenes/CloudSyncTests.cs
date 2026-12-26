using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Cloud sync with a fake cloud and temporary save files. Nothing here proves EOS stores a file.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class CloudSyncTests
{
    private const string Folder = "user://test_cloud_sync";

    /// <summary>The cloud, in memory.</summary>
    private sealed class FakeCloud : ICloudRemote
    {
        public string Text = "";
        public string Player = "p1";
        public bool Reachable = true;

        /// <summary>The logged-in player.</summary>
        public string PlayerId => Player;

        /// <summary>The stored text, or not ok when unreachable.</summary>
        public Task<(bool Ok, string Text)> LoadCloudAsync() => Task.FromResult((Reachable, Reachable ? Text : ""));

        /// <summary>Stores the text when reachable.</summary>
        public Task<bool> SaveCloudAsync(string text)
        {
            if (Reachable) Text = text;
            return Task.FromResult(Reachable);
        }
    }

    private static string Real => ProjectSettings.GlobalizePath(Folder);

    /// <summary>Starts each test with no temporary files.</summary>
    [GdUnit4.BeforeTest]
    public void Before() => Clean();

    /// <summary>Leaves none behind. A separate method: gdUnit4 rejects both attributes on one.</summary>
    [GdUnit4.AfterTest]
    public void After() => Clean();

    /// <summary>Removes the temporary files.</summary>
    private static void Clean()
    {
        if (Directory.Exists(Real))
            foreach (string file in Directory.GetFiles(Real))
                File.Delete(file);
    }

    /// <summary>A local store with one campaign per character.</summary>
    private static LocalSaveStore Store(string name, params string[] characters)
    {
        var store = new LocalSaveStore(Path.Combine(Real, name));
        foreach (string character in characters)
            store.CreateSlot(character);
        return store;
    }

    /// <summary>A sync with its own record of the last agreement.</summary>
    private static CloudSync Sync(LocalSaveStore store, FakeCloud cloud, string state = "state.json") => new(store, cloud, Folder + "/" + state);

    /// <summary>The decision table.</summary>
    [GdUnit4.TestCase]
    public void Decide()
    {
        (string, string, string, bool, CloudSync.Action)[] rows =
        {
            ("a", "", "", false, CloudSync.Action.Upload), ("a", "", "", true, CloudSync.Action.Nothing), ("a", "a", "", false, CloudSync.Action.Nothing),
            ("b", "a", "a", false, CloudSync.Action.Upload), ("a", "b", "a", false, CloudSync.Action.Download), ("b", "c", "a", false, CloudSync.Action.Ask),
            ("a", "b", "", false, CloudSync.Action.Ask), ("e", "b", "", true, CloudSync.Action.Download), ("e", "b", "b", true, CloudSync.Action.Ask),
        };
        foreach (var (local, cloud, agreed, empty, action) in rows)
            Assert.That(CloudSync.Decide(local, cloud, agreed, empty), Is.EqualTo(action), $"{local} {cloud} {agreed} {empty}");
    }

    /// <summary>One computer uploads, an empty second one downloads, and a later change travels back.</summary>
    [GdUnit4.TestCase]
    public async Task RoundTripBetweenTwoComputers()
    {
        var cloud = new FakeCloud();
        var first = Store("first.json", "Cyber Shogun");
        var second = Store("second.json");
        var fromFirst = Sync(first, cloud, "first_state.json");
        var fromSecond = Sync(second, cloud, "second_state.json");
        Assert.That(await fromFirst.SyncAsync("p1", true), Is.EqualTo(CloudSync.Result.Uploaded));
        Assert.That(await fromSecond.SyncAsync("p1", true), Is.EqualTo(CloudSync.Result.Downloaded));
        Assert.That(second.ListSlots().Count, Is.EqualTo(1));
        second.CreateSlot("Oceanus");
        Assert.That(fromSecond.LocalChanged("p1"), Is.True);
        Assert.That(await fromSecond.SyncAsync("p1", true), Is.EqualTo(CloudSync.Result.Uploaded));
        Assert.That(await fromFirst.SyncAsync("p1", false), Is.EqualTo(CloudSync.Result.Waiting));
        Assert.That(first.ListSlots().Count, Is.EqualTo(1));
        Assert.That(await fromFirst.SyncAsync("p1", true), Is.EqualTo(CloudSync.Result.Downloaded));
        Assert.That(first.ListSlots().Count, Is.EqualTo(2));
    }

    /// <summary>Changes on both sides wait for the player, and the losing copy is kept.</summary>
    [GdUnit4.TestCase]
    public async Task ConflictWaitsForThePlayer()
    {
        var cloud = new FakeCloud { Text = Store("other.json", "Oceanus", "Apex Titan").ExportData() };
        var store = Store("mine.json", "Cyber Shogun");
        var sync = Sync(store, cloud);
        Assert.That(await sync.SyncAsync("p1", true), Is.EqualTo(CloudSync.Result.Conflict));
        Assert.That(sync.Conflict.Cloud.Campaigns, Is.EqualTo(2));
        Assert.That(store.ListSlots().Count, Is.EqualTo(1));
        Assert.That(await sync.ResolveAsync("p1", false), Is.EqualTo(CloudSync.Result.Uploaded));
        Assert.That(sync.Conflict, Is.Null);
        Assert.That(CloudSync.Summarize(cloud.Text).Campaigns, Is.EqualTo(1));
        Assert.That(CloudSync.Summarize(File.ReadAllText(Path.Combine(Real, "cloud-replaced.json"))).Campaigns, Is.EqualTo(2));
    }

    /// <summary>Choosing the cloud replaces this computer's saves and keeps the old file.</summary>
    [GdUnit4.TestCase]
    public async Task ChoosingTheCloudKeepsTheOldFile()
    {
        var cloud = new FakeCloud { Text = Store("other.json", "Oceanus", "Apex Titan").ExportData() };
        var store = Store("mine.json", "Cyber Shogun");
        var sync = Sync(store, cloud);
        await sync.SyncAsync("p1", true);
        Assert.That(await sync.ResolveAsync("p1", true), Is.EqualTo(CloudSync.Result.Downloaded));
        Assert.That(store.ListSlots().Count, Is.EqualTo(2));
        Assert.That(File.Exists(Path.Combine(Real, "mine.json.before-cloud")), Is.True);
    }

    /// <summary>Nothing is written when the cloud cannot be read, holds something else, or the player changed.</summary>
    [GdUnit4.TestCase]
    public async Task NothingIsWrittenWhenInDoubt()
    {
        var cloud = new FakeCloud();
        var sync = Sync(Store("mine.json", "Cyber Shogun"), cloud);
        cloud.Reachable = false;
        Assert.That(await sync.SyncAsync("p1", true), Is.EqualTo(CloudSync.Result.Failed));
        cloud.Reachable = true;
        cloud.Text = "not a save";
        Assert.That(await sync.SyncAsync("p1", true), Is.EqualTo(CloudSync.Result.Failed));
        Assert.That(cloud.Text, Is.EqualTo("not a save"));
        cloud.Text = "";
        cloud.Player = "p2";
        Assert.That(await sync.SyncAsync("p1", true), Is.EqualTo(CloudSync.Result.Failed));
        Assert.That(cloud.Text, Is.Empty);
    }
}
