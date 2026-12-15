#nullable enable
using System;
using System.IO;
using NUnit.Framework;
using SQLite;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Smoke test for the vendored SQLite plugin (<c>Assets/Plugins/SQLite</c> plus
    /// <c>Scripts/Sqlite/SQLite.cs</c>). It proves the native library for the current Editor
    /// platform loads and that a database survives being closed and reopened. It does not cover the
    /// Android, iOS, macOS or Linux libraries, which can only be checked on those platforms.
    /// </summary>
    public class SqliteNativeLibraryTests
    {
        private string _folder = "";

        /// <summary>Gives each test its own empty temporary folder.</summary>
        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "axiom-sqlite-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        /// <summary>Removes the temporary folder, including the database and its WAL files.</summary>
        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>A row written in WAL mode is still there after the connection is closed and reopened.</summary>
        [Test]
        public void ARowSurvivesClosingAndReopeningTheDatabase()
        {
            var path = Path.Combine(_folder, "test.db");
            using (var db = new SQLiteConnection(path))
            {
                db.ExecuteScalar<string>("PRAGMA journal_mode=WAL");
                db.Execute("CREATE TABLE t (k TEXT PRIMARY KEY, v TEXT NOT NULL)");
                db.Execute("INSERT INTO t (k, v) VALUES (?, ?)", "slot", "{\"level\":4}");
            }

            using var again = new SQLiteConnection(path);
            Assert.That(again.ExecuteScalar<string>("SELECT v FROM t WHERE k = ?", "slot"), Is.EqualTo("{\"level\":4}"));
        }

        /// <summary>A transaction that is rolled back leaves the earlier data untouched, which the save store relies on.</summary>
        [Test]
        public void ARolledBackTransactionLeavesEarlierDataUntouched()
        {
            using var db = new SQLiteConnection(Path.Combine(_folder, "test.db"));
            db.Execute("CREATE TABLE t (k TEXT PRIMARY KEY, v TEXT NOT NULL)");
            db.Execute("INSERT INTO t (k, v) VALUES ('a', 'old')");

            db.BeginTransaction();
            db.Execute("UPDATE t SET v = 'new' WHERE k = 'a'");
            db.Rollback();

            Assert.That(db.ExecuteScalar<string>("SELECT v FROM t WHERE k = 'a'"), Is.EqualTo("old"));
        }
    }
}
