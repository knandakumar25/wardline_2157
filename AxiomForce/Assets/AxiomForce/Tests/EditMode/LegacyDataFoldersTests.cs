using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace AxiomForce.Tests
{
    /// <summary>Copying a player's files from the folder an earlier product name used, using temporary folders.</summary>
    public sealed class LegacyDataFoldersTests
    {
        private string _root;
        private string _old;
        private string _new;
        private readonly List<string> _log = new();

        /// <summary>Makes an old and a new folder laid out like LocalLow/company/product.</summary>
        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "axiom-legacy-" + System.Guid.NewGuid());
            _old = Path.Combine(_root, "Axiom Force", "Axiom Force");
            _new = Path.Combine(_root, "Axiom Force", "Wardline 2157");
            Directory.CreateDirectory(_old);
            _log.Clear();
        }

        /// <summary>Removes the temporary folders.</summary>
        [TearDown]
        public void TearDown() => Directory.Delete(_root, true);

        /// <summary>Writes a file, creating its folders.</summary>
        private static void Write(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }

        /// <summary>The earlier folder is found next to the current one, and the current one is never listed.</summary>
        [Test]
        public void LocationsListsEarlierFoldersButNotTheCurrentOne()
        {
            var found = LegacyDataFolders.Locations(_new, ("Axiom Force", "Axiom Force"), ("Axiom Force", "Wardline 2157"));

            Assert.That(found.Select(Path.GetFullPath), Is.EqualTo(new[] { Path.GetFullPath(_old) }));
        }

        /// <summary>Saves are copied across, the earlier folder is left as it was, and Unity's own logs are skipped.</summary>
        [Test]
        public void CopiesSavesAndLeavesTheEarlierFolderAlone()
        {
            Write(Path.Combine(_old, "saves", "abc", "axiom.db"), "data");
            Write(Path.Combine(_old, "Player.log"), "log");

            bool copied = LegacyDataFolders.CopyIfNeeded(_new, new[] { _old }, "saves", _log.Add);

            Assert.That(copied, Is.True);
            Assert.That(File.ReadAllText(Path.Combine(_new, "saves", "abc", "axiom.db")), Is.EqualTo("data"));
            Assert.That(File.Exists(Path.Combine(_new, "Player.log")), Is.False);
            Assert.That(File.Exists(Path.Combine(_old, "saves", "abc", "axiom.db")), Is.True);
            Assert.That(_log, Has.Count.EqualTo(1));
        }

        /// <summary>A new folder that already holds saves wins; nothing older is copied over it.</summary>
        [Test]
        public void NeverOverwritesExistingData()
        {
            Write(Path.Combine(_old, "saves", "abc", "axiom.db"), "old");
            Write(Path.Combine(_new, "saves", "abc", "axiom.db"), "new");

            bool copied = LegacyDataFolders.CopyIfNeeded(_new, new[] { _old }, "saves", _log.Add);

            Assert.That(copied, Is.False);
            Assert.That(File.ReadAllText(Path.Combine(_new, "saves", "abc", "axiom.db")), Is.EqualTo("new"));
        }

        /// <summary>After the first run, later saves in the earlier folder are not copied again.</summary>
        [Test]
        public void RunsOnlyOnce()
        {
            Write(Path.Combine(_old, "saves", "abc", "axiom.db"), "data");
            LegacyDataFolders.CopyIfNeeded(_new, new[] { _old }, "saves", _log.Add);
            Directory.Delete(Path.Combine(_new, "saves"), true);

            bool again = LegacyDataFolders.CopyIfNeeded(_new, new[] { _old }, "saves", _log.Add);

            Assert.That(again, Is.False);
            Assert.That(Directory.Exists(Path.Combine(_new, "saves")), Is.False);
        }

        /// <summary>With no earlier folder nothing happens and nothing is reported.</summary>
        [Test]
        public void DoesNothingWhenThereIsNoEarlierFolder()
        {
            Directory.Delete(_old, true);

            bool copied = LegacyDataFolders.CopyIfNeeded(_new, new[] { _old }, "saves", _log.Add);

            Assert.That(copied, Is.False);
            Assert.That(_log, Is.Empty);
        }

        /// <summary>An earlier folder holding only Unity's logs counts as empty.</summary>
        [Test]
        public void IgnoresAnEarlierFolderWithOnlyLogs()
        {
            Write(Path.Combine(_old, "Player.log"), "log");

            Assert.That(LegacyDataFolders.CopyIfNeeded(_new, new[] { _old }, "saves", _log.Add), Is.False);
        }
    }
}
