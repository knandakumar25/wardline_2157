#if TOOLS
using Godot;

namespace Wardline;

/// <summary>
/// Adds Epic's EOS framework to an iOS export, embedded in the app. It does nothing for other platforms.
/// The framework stays in thirdparty/eos_sdk, which is kept out of Git.
/// </summary>
[Tool]
public partial class EosIosExportPlugin : EditorExportPlugin
{
    private const string Framework = "res://thirdparty/eos_sdk/SDK/Bin/IOS/EOSSDK.xcframework";

    /// <summary>The name Godot lists this export plugin under.</summary>
    public override string _GetName() => "EOS iOS";

    /// <summary>iOS only.</summary>
    public override bool _SupportsPlatform(EditorExportPlatform platform) => platform.GetOsName() == "iOS";

    /// <summary>
    /// Queues the framework for the Xcode project. A missing SDK is reported as an error; Godot offers no
    /// way to cancel the export from here.
    /// </summary>
    public override void _ExportBegin(string[] features, bool isDebug, string path, uint flags)
    {
        if (System.Array.IndexOf(features, "ios") < 0)
            return;
        if (!DirAccess.DirExistsAbsolute(ProjectSettings.GlobalizePath(Framework)))
            GD.PushError("EOS iOS export: Epic's framework is missing. Run: python -I tools/setup_eos_sdk.py (path to the SDK zip).");
        else
            AddAppleEmbeddedPlatformEmbeddedFramework(ProjectSettings.GlobalizePath(Framework));
    }
}
#endif
