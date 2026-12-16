using System;
using System.IO;
using NUnit.Framework;

namespace AxiomForce.Tests
{
    /// <summary>Checks that the game opens one local set of saves and brings earlier players' progress into it.</summary>
    public sealed class LocalPlayerSavesTests
    {
        private string _root, _data;

        /// <summary>Uses a data folder shaped like Unity's (company, then product) inside a temporary folder.</summary>
        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "wardline-local-saves-" + Guid.NewGuid().ToString("N"));
            _data = Path.Combine(_root, "Axiom Force", "Wardline 2157");
            Directory.CreateDirectory(_data);
        }

        /// <summary>Removes everything the test wrote.</summary>
        [TearDown]
        public void TearDown() => Directory.Delete(_root, true);

        /// <summary>Opens the saves as the game does.</summary>
        private LocalSaveStore Open() => LocalPlayerSaves.Open(_data, _ => { });

        /// <summary>Writes one campaign, started with the given operative, as an earlier build would have.</summary>
        private string Earlier(string dataFolder, string player, string character)
        {
            string folder = Path.Combine(dataFolder, "saves", player);
            new LocalSaveStore(folder).CreateSlotAsync(character).GetAwaiter().GetResult();
            return folder;
        }

        /// <summary>The operatives of the campaigns the game would show.</summary>
        private string[] Characters()
        {
            using var store = Open();
            var slots = store.ListSlotsAsync().GetAwaiter().GetResult();
            var result = new string[slots.Count];
            for (int i = 0; i < slots.Count; i++) result[i] = slots[i].Character;
            return result;
        }

        /// <summary>A fresh install opens empty saves.</summary>
        [Test]
        public void FreshInstallStartsEmpty() => Assert.That(Characters(), Is.Empty);

        /// <summary>A campaign saved in one session is there in the next.</summary>
        [Test]
        public void ProgressSurvivesReopening()
        {
            using (var store = Open()) store.CreateSlotAsync("kept").GetAwaiter().GetResult();
            Assert.That(Characters(), Is.EqualTo(new[] { "kept" }));
        }

        /// <summary>Progress made while signed in to Epic is still there, and its original files are untouched.</summary>
        [Test]
        public void AdoptsAnEpicPlayersSaves()
        {
            string folder = Earlier(_data, "0002abc", "epic");
            string before = File.ReadAllText(Path.Combine(folder, "slot_1.json"));
            Assert.That(Characters(), Is.EqualTo(new[] { "epic" }));
            Assert.That(File.ReadAllText(Path.Combine(folder, "slot_1.json")), Is.EqualTo(before));
        }

        /// <summary>With several earlier players, the one who played last wins.</summary>
        [Test]
        public void AdoptsTheMostRecentlyUsedPlayer()
        {
            string older = Earlier(_data, "aaa", "older");
            foreach (string file in Directory.GetFiles(older)) File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-3));
            Earlier(_data, "bbb", "newer");
            Assert.That(Characters(), Is.EqualTo(new[] { "newer" }));
        }

        /// <summary>Saves from the folder used before the game was renamed are found too.</summary>
        [Test]
        public void AdoptsSavesFromBeforeTheRename()
        {
            Earlier(Path.Combine(_root, "Axiom Force", "Axiom Force"), "0002abc", "renamed");
            Assert.That(Characters(), Is.EqualTo(new[] { "renamed" }));
        }

        /// <summary>Once local saves exist they are never replaced by an earlier player's.</summary>
        [Test]
        public void AdoptsOnlyOnce()
        {
            using (var store = Open()) store.CreateSlotAsync("mine").GetAwaiter().GetResult();
            Earlier(_data, "0002abc", "stale");
            Assert.That(Characters(), Is.EqualTo(new[] { "mine" }));
        }

        /// <summary>A copy that was interrupted is redone rather than opened half finished.</summary>
        [Test]
        public void RedoesAnInterruptedCopy()
        {
            Earlier(_data, "0002abc", "whole");
            Directory.CreateDirectory(Path.Combine(_data, "saves", LocalPlayerSaves.FolderName + ".copying"));
            Assert.That(Characters(), Is.EqualTo(new[] { "whole" }));
        }
    }
}
