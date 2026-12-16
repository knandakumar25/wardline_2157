using System;
using System.Collections.Generic;
using System.IO;

namespace AxiomForce
{
    /// <summary>
    /// Copies the player's files from the folder an earlier build used into the folder the current build uses.
    /// Unity keeps a game's files in <c>LocalLow/&lt;company&gt;/&lt;product&gt;</c>, so renaming the product (or company)
    /// silently points the game at an empty folder and the player's saves seem to vanish. This copies them over once.
    /// The earlier folder is only read, never changed or deleted, so it stays as a backup.
    /// </summary>
    public static class LegacyDataFolders
    {
        /// <summary>Name of the file written in the new folder once the check has been made, so it runs once.</summary>
        public const string DoneMarker = "legacy-copy.done";

        /// <summary>Files and folders Unity or the platform writes itself; they are not the player's data.</summary>
        private static readonly string[] Skipped = { "Player.log", "Player-prev.log", "output_log.txt", "Unity", "Crashes" };

        /// <summary>
        /// Works out the folders earlier builds used, given where the current build keeps its files.
        /// </summary>
        /// <param name="persistentDataPath">Unity's <c>Application.persistentDataPath</c> for the current build.</param>
        /// <param name="earlier">(company, product) pairs earlier builds used.</param>
        /// <returns>The earlier folders, never including the current one.</returns>
        public static IReadOnlyList<string> Locations(string persistentDataPath, params (string Company, string Product)[] earlier)
        {
            string current = Path.GetFullPath(persistentDataPath).TrimEnd('\\', '/');
            // persistentDataPath is <root>/<company>/<product>, so the root is two levels up.
            string? root = Path.GetDirectoryName(Path.GetDirectoryName(current));
            var result = new List<string>();
            if (root == null) return result;
            foreach (var (company, product) in earlier)
            {
                string folder = Path.GetFullPath(Path.Combine(root, company, product)).TrimEnd('\\', '/');
                if (!string.Equals(folder, current, StringComparison.OrdinalIgnoreCase)) result.Add(folder);
            }
            return result;
        }

        /// <summary>
        /// Copies the first earlier folder that holds files into <paramref name="newFolder"/>, unless the new folder
        /// already holds the player's data or the copy was already done. Existing files are never overwritten.
        /// A failed copy leaves no marker, so the next start tries again.
        /// </summary>
        /// <param name="newFolder">The folder the current build uses.</param>
        /// <param name="earlierFolders">Folders earlier builds used, most recent first.</param>
        /// <param name="dataMarker">Relative path that exists in the new folder once it holds real data.</param>
        /// <param name="log">Receives a plain sentence about what happened or went wrong.</param>
        /// <returns>True when files were copied.</returns>
        public static bool CopyIfNeeded(string newFolder, IEnumerable<string> earlierFolders, string dataMarker, Action<string> log)
        {
            try
            {
                Directory.CreateDirectory(newFolder);
                string marker = Path.Combine(newFolder, DoneMarker);
                if (File.Exists(marker)) return false;
                if (Exists(Path.Combine(newFolder, dataMarker)))
                {
                    // The new folder already has the player's data; it wins over anything older.
                    File.WriteAllText(marker, "The new folder already held data; nothing was copied.");
                    return false;
                }
                foreach (string old in earlierFolders)
                {
                    if (!Directory.Exists(old) || !HasPlayerFiles(old)) continue;
                    CopyFolder(old, newFolder);
                    File.WriteAllText(marker, "Copied from " + old);
                    log("Copied saves from the earlier folder " + old + " to " + newFolder + ". The earlier folder was left as it was.");
                    return true;
                }
                File.WriteAllText(marker, "No earlier folder held files.");
                return false;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                log("Could not copy saves from an earlier folder: " + error.Message + " It will be tried again next start.");
                return false;
            }
        }

        /// <summary>Whether a file or folder exists at the path.</summary>
        private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

        /// <summary>Whether the folder holds anything besides the files Unity writes itself.</summary>
        private static bool HasPlayerFiles(string folder)
        {
            foreach (string entry in Directory.GetFileSystemEntries(folder))
                if (Array.IndexOf(Skipped, Path.GetFileName(entry)) < 0) return true;
            return false;
        }

        /// <summary>Copies every file under <paramref name="from"/> to <paramref name="to"/>, skipping existing files and Unity's own.</summary>
        private static void CopyFolder(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
            {
                string name = Path.GetFileName(file);
                if (Array.IndexOf(Skipped, name) >= 0) continue;
                string target = Path.Combine(to, name);
                if (!File.Exists(target)) File.Copy(file, target);
            }
            foreach (string directory in Directory.GetDirectories(from))
            {
                string name = Path.GetFileName(directory);
                if (Array.IndexOf(Skipped, name) >= 0) continue;
                CopyFolder(directory, Path.Combine(to, name));
            }
        }
    }
}
