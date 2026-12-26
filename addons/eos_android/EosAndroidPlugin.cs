#if TOOLS
using Godot;

namespace Wardline;

/// <summary>Editor plugin that registers <see cref="EosAndroidExportPlugin"/> while it is enabled.</summary>
[Tool]
public partial class EosAndroidPlugin : EditorPlugin
{
    private EosAndroidExportPlugin _export;

    /// <summary>Adds the export plugin.</summary>
    public override void _EnterTree()
    {
        _export = new EosAndroidExportPlugin();
        AddExportPlugin(_export);
    }

    /// <summary>Removes the export plugin.</summary>
    public override void _ExitTree()
    {
        RemoveExportPlugin(_export);
        _export = null;
    }
}
#endif
