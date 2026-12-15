using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AxiomForce.Editor
{
    /// <summary>
    /// Player build entry point for the opt-in local export (unity-export/export.ps1), invoked with
    /// <c>-executeMethod AxiomForce.Editor.BuildScript.PerformBuild -buildTarget X -buildOutput path</c>.
    /// Adapted from Wardline: Circuit 2157's BuildScript. It builds every enabled Build Settings scene for
    /// the active build target and throws (so the batch-mode Editor exits non-zero) when the build
    /// fails or there is nothing to build. macOS output is an unsigned .app and iOS output is an Xcode project folder (signing, notarization and archiving happen on a Mac). Exports run only after the owner names a target.
    /// </summary>
    public static class BuildScript
    {
        /// <summary>Builds the player for the active target to -buildOutput (or a default path under Builds/).</summary>
        public static void PerformBuild()
        {
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            string output = GetArg("-buildOutput") ?? DefaultOutputFor(target);
            string directory = Path.GetDirectoryName(output);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            // The Android target must produce an .aab (the Play Store format), not an .apk.
            if (target == BuildTarget.Android)
                EditorUserBuildSettings.buildAppBundle = output.EndsWith(".aab", StringComparison.OrdinalIgnoreCase);

            ApplyApplicationIcon();

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
                throw new InvalidOperationException("No enabled scenes found in EditorBuildSettings.");

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = target,
                options = BuildOptions.None,
            });
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build failed for {target}: {summary.result} ({summary.totalErrors} errors).");
            Debug.Log($"Build succeeded for {target}: {summary.totalSize} bytes -> {output}");
        }

        /// <summary>
        /// Sets the default application icon from <c>Resources/assets/icons/axiom_force.png</c> (the original project's
        /// <c>config/icon</c>). Unity derives the Windows .ico, the macOS icon and the mobile launcher icons from it, so no
        /// separate .ico file is kept. Done at build time so the build does not depend on hand-edited player settings.
        /// </summary>
        private static void ApplyApplicationIcon()
        {
            const string path = "Assets/AxiomForce/Resources/assets/icons/axiom_force.png";
            var icon = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (icon == null)
            {
                Debug.LogWarning("Application icon not found at " + path + "; the build keeps Unity's default icon.");
                return;
            }
            UnityEditor.PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, UnityEditor.IconKind.Any);
        }

        /// <summary>Default output path per target, matching unity-export/export.sh.</summary>
        private static string DefaultOutputFor(BuildTarget target) => target switch
        {
            BuildTarget.StandaloneLinux64 => "Builds/linux/AxiomForce.x86_64",
            BuildTarget.StandaloneWindows64 => "Builds/windows/AxiomForce.exe",
            BuildTarget.Android => "Builds/android/AxiomForce.aab",
            BuildTarget.StandaloneOSX => "Builds/macos/AxiomForce.app",
            BuildTarget.iOS => "Builds/ios/xcode-project",
            _ => $"Builds/{target}/AxiomForce",
        };

        /// <summary>Returns the value after command-line argument <paramref name="name"/>, or null.</summary>
        private static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.Ordinal))
                    return args[i + 1];
            return null;
        }
    }
}
