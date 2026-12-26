#if TOOLS
using Godot;

namespace Wardline;

/// <summary>
/// Adds what Epic's EOS SDK needs to an Android export: the startup library (built by
/// tools/build_eos_android_plugin.py), Epic's AAR, its dependencies, core library desugaring and the
/// login URL scheme string that Epic's manifest refers to. It does nothing for other platforms.
/// </summary>
[Tool]
public partial class EosAndroidExportPlugin : EditorExportPlugin
{
    private const string StartupAar = "eos_android/bin/eos-startup.aar";
    private const string EpicAar = "res://thirdparty/eos_sdk/SDK/Bin/Android/static-stdc++/aar/eossdk-StaticSTDC-release.aar";

    /// <summary>The name Godot lists this export plugin under.</summary>
    public override string _GetName() => "EOS Android";

    /// <summary>Android only.</summary>
    public override bool _SupportsPlatform(EditorExportPlatform platform) => platform.GetOsName() == "Android";

    /// <summary>Libraries need Godot's Gradle build.</summary>
    public override Godot.Collections.Dictionary _GetExportOptionsOverrides(EditorExportPlatform platform) =>
        _SupportsPlatform(platform) ? new Godot.Collections.Dictionary { ["gradle_build/use_gradle_build"] = true } : new();

    /// <summary>
    /// The startup library (relative to res://addons) and Epic's AAR (absolute, because Epic's SDK is
    /// kept outside addons and out of Git).
    /// </summary>
    public override string[] _GetAndroidLibraries(EditorExportPlatform platform, bool debug) =>
        new[] { StartupAar, ProjectSettings.GlobalizePath(EpicAar) };

    /// <summary>The libraries Epic's Java code uses.</summary>
    public override string[] _GetAndroidDependencies(EditorExportPlatform platform, bool debug) => EosAndroidSetup.Dependencies;

    /// <summary>
    /// Prepares the installed Android build template: desugaring in build.gradle and the login scheme
    /// resource. Problems are reported as errors; Godot offers no way to cancel the export from here.
    /// </summary>
    public override void _ExportBegin(string[] features, bool isDebug, string path, uint flags)
    {
        if (System.Array.IndexOf(features, "android") < 0)
            return;
        if (!FileAccess.FileExists("res://addons/" + StartupAar))
            Fail("The startup library is missing. Run: python -I tools/build_eos_android_plugin.py");
        if (!FileAccess.FileExists(EpicAar))
            Fail("Epic's Android library is missing. Run: python -I tools/setup_eos_sdk.py (path to the SDK zip).");

        string custom = GetOption("gradle_build/gradle_build_directory").AsString().Trim();
        string build = (custom.Length == 0 ? "res://android" : custom).PathJoin("build");
        string gradlePath = build.PathJoin("build.gradle");
        if (!FileAccess.FileExists(gradlePath))
        {
            Fail($"No Android build template in {build}. Use Project > Install Android Build Template.");
            return;
        }
        string patched = EosAndroidSetup.EnableDesugaring(FileAccess.GetFileAsString(gradlePath));
        if (patched == null)
            Fail($"Could not turn on core library desugaring in {gradlePath}.");
        else
            Write(gradlePath, patched);

        var config = new ConfigFile();
        string clientId = config.Load("res://eos_config.cfg") == Error.Ok ? config.GetValue("eos", "client_id", "").AsString().Trim() : "";
        if (clientId.Length == 0)
            Fail("eos_config.cfg has no client_id, so Epic's login scheme cannot be written.");
        else
            Write(build.PathJoin("res/values/eos_scheme.xml"), EosAndroidSetup.SchemeResource(clientId));
    }

    /// <summary>Writes a text file, creating its folder.</summary>
    private static void Write(string path, string text)
    {
        DirAccess.MakeDirRecursiveAbsolute(path.GetBaseDir());
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (file == null)
            Fail($"Could not write {path}: {FileAccess.GetOpenError()}");
        else
            file.StoreString(text);
    }

    /// <summary>Reports an export problem.</summary>
    private static void Fail(string message) => GD.PushError("EOS Android export: " + message);
}
#endif
