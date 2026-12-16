#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AxiomForce
{
    /// <summary>
    /// Opens the one set of saves the game plays with, in <c>saves/local</c> under Unity's data folder. There is no
    /// sign-in: whoever runs the game on this computer gets these saves. Builds that had Epic sign-in kept a folder per
    /// Epic player, so the most recently used of those is copied in once.
    /// </summary>
    internal static class LocalPlayerSaves
    {
        /// <summary>Name of the save folder under <c>saves</c>.</summary>
        internal const string FolderName = "local";
        private const string Unreadable = "The saves on this computer could not be read.";

        /// <summary>
        /// The opener for this run, or null in headless runs and Unity tests, which must never read or write the
        /// player's real saves. Tests supply their own store through <see cref="SaveStore.Current"/>.
        /// </summary>
        internal static Func<ISaveStore>? ForThisRun() =>
            CanUsePlayerFolder() ? () => Open(Application.persistentDataPath, Debug.Log) : null;

        /// <summary>Opens the saves under <paramref name="dataFolder"/>, first bringing over any from earlier builds.</summary>
        /// <param name="dataFolder">Unity's persistent data folder, or a temporary folder in tests.</param>
        /// <param name="log">Receives a plain sentence about anything copied or gone wrong.</param>
        /// <exception cref="SaveStoreException">The saves cannot be read, or earlier saves could not be copied yet.</exception>
        internal static LocalSaveStore Open(string dataFolder, Action<string> log)
        {
            // The product was once named "Axiom Force". A copy that failed leaves no marker; opening empty saves then
            // would hide the earlier ones for good, so the player gets Retry instead.
            LegacyDataFolders.CopyIfNeeded(dataFolder,
                LegacyDataFolders.Locations(dataFolder, ("Axiom Force", "Axiom Force")), "saves", log);
            if (!File.Exists(Path.Combine(dataFolder, LegacyDataFolders.DoneMarker))) throw new SaveStoreException(Unreadable);

            string root = Path.Combine(dataFolder, "saves");
            string folder = Path.Combine(root, FolderName);
            try
            {
                AdoptEarlierSaves(root, folder, log);
                Directory.CreateDirectory(folder);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                log("The saves could not be prepared: " + error.Message);
                throw new SaveStoreException(Unreadable);
            }

            var files = SqliteSaveFiles.Open(Path.Combine(folder, SqliteSaveFiles.DatabaseFileName), folder, log);
            try { return new LocalSaveStore(files); }
            catch
            {
                (files as IDisposable)?.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Copies the most recently written per-player folder into <paramref name="folder"/>, only while that folder does
        /// not exist. The copy is staged and then renamed, so an interrupted copy is not mistaken for a finished one. The
        /// earlier folders are never changed.
        /// </summary>
        private static void AdoptEarlierSaves(string root, string folder, Action<string> log)
        {
            if (Directory.Exists(folder) || !Directory.Exists(root)) return;
            string staging = folder + ".copying";
            var newest = new DirectoryInfo(root).GetDirectories()
                .Where(candidate => !string.Equals(candidate.FullName, Path.GetFullPath(staging), StringComparison.OrdinalIgnoreCase))
                .Select(candidate => (Folder: candidate, Saves: candidate.GetFiles().Where(IsSave).ToArray()))
                .Where(candidate => candidate.Saves.Length > 0)
                .OrderByDescending(candidate => candidate.Saves.Max(file => file.LastWriteTimeUtc))
                .Select(candidate => candidate.Folder)
                .FirstOrDefault();
            if (newest == null) return;

            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            Directory.CreateDirectory(staging);
            foreach (FileInfo file in newest.GetFiles())
            {
                // sync.json only described what had been uploaded to Epic.
                if (file.Name != "sync.json") file.CopyTo(Path.Combine(staging, file.Name));
            }
            Directory.Move(staging, folder);
            log("Copied the saves from " + newest.FullName + " to " + folder + ". The earlier folder was left as it was.");
        }

        /// <summary>Whether a file is a campaign save or a save database.</summary>
        private static bool IsSave(FileInfo file) => file.Name == SqliteSaveFiles.DatabaseFileName
            || (file.Name.StartsWith("slot_", StringComparison.Ordinal) && file.Name.Contains(".json"));

        /// <summary>False in headless launches and while the Unity Test Framework is running.</summary>
        internal static bool CanUsePlayerFolder()
        {
            if (!Application.isPlaying || Application.isBatchMode) return false;
            foreach (var arg in Environment.GetCommandLineArgs())
            {
                if (arg.Equals("-runTests", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("-testPlatform", StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            // The Test Framework creates this object in its bootstrap scene before any Play Mode tests run.
            var runner = Type.GetType("UnityEngine.TestTools.TestRunner.PlaymodeTestsController, UnityEngine.TestRunner");
            if (runner == null) return true;
            // Once the runner sets HideFlags.DontSave, Unity's scene search can no longer see it.
            var active = runner.GetProperty("ActiveController", BindingFlags.Public | BindingFlags.Static)?
                .GetValue(null) as Object;
            return active == null && Object.FindAnyObjectByType(runner, FindObjectsInactive.Include) == null;
        }
    }
}
