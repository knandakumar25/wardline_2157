using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AxiomForce.Compat;
using UnityEditor;

namespace AxiomForce.Editor
{
    /// <summary>
    /// Writes <c>Resources/AudioTrimTable.txt</c>, the per-file MP3 trim table that <see cref="AxAudioTrim"/>
    /// reads, and keeps it current whenever an MP3 under the original mirror changes.
    /// </summary>
    /// <remarks>
    /// Every <c>.mp3</c> under <see cref="AxAssetImport.ResourcesAssetsRoot"/> is read and passed to
    /// <see cref="AxMp3Gapless.TryGetTrim"/>; only tagged files get a line
    /// (<c>app://path TAB start TAB count</c>), sorted ordinally, LF line ends. Like
    /// <see cref="AssetIndexBuilder"/>, the file is rewritten only when its text changes, so it never
    /// triggers a pointless re-import. Phase 5f.
    /// </remarks>
    public class AudioTrimTableBuilder : AssetPostprocessor
    {
        /// <summary>Project-relative path of the generated table.</summary>
        public const string TableAssetPath = "Assets/AxiomForce/Resources/AudioTrimTable.txt";

        private const string ResourcesRoot = "Assets/AxiomForce/Resources/";
        private static bool _rebuildQueued;

        /// <summary>Builds the table lines from the MP3 files on disk, sorted ordinally by path.</summary>
        public static List<string> CollectLines()
        {
            string root = AxAssetImport.ResourcesAssetsRoot.TrimEnd('/');
            var lines = new List<string>();
            if (!Directory.Exists(root)) return lines;
            foreach (string file in Directory.EnumerateFiles(root, "*.mp3", SearchOption.AllDirectories))
            {
                if (!AxMp3Gapless.TryGetTrim(File.ReadAllBytes(file), out var trim)) continue;
                string res = AssetPaths.Prefix + file.Replace('\\', '/').Substring(ResourcesRoot.Length);
                lines.Add($"{res}\t{trim.StartSample}\t{trim.SampleCount}");
            }
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        /// <summary>Rebuilds the table now, writing it only if the content changed. Returns true when it was rewritten.</summary>
        [MenuItem("Wardline 2157/Rebuild Audio Trim Table")]
        public static bool Rebuild()
        {
            var lines = CollectLines();
            string text = lines.Count == 0 ? "" : string.Join("\n", lines) + "\n";
            if (File.Exists(TableAssetPath) && File.ReadAllText(TableAssetPath) == text)
            {
                AxAudioTrim.Invalidate();
                return false;
            }
            File.WriteAllText(TableAssetPath, text, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(TableAssetPath, ImportAssetOptions.ForceUpdate);
            AxAudioTrim.Invalidate();
            return true;
        }

        /// <summary>Unity calls this after any import; queues one rebuild when an MP3 in the original mirror was added, removed or moved.</summary>
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool touched = imported.Concat(deleted).Concat(moved).Concat(movedFrom)
                .Any(p => AxAssetImport.IsGameAsset(p) && p.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase));
            if (!touched || _rebuildQueued) return;
            _rebuildQueued = true;
            // Writing files inside the import callback is not allowed; run once the import has finished.
            EditorApplication.delayCall += () => { _rebuildQueued = false; Rebuild(); };
        }
    }
}
