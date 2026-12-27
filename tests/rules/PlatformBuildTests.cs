using Epic.OnlineServices.Version;
using Godot;
using NUnit.Framework;

namespace Wardline;

/// <summary>
/// What each export needs for Epic's services. Only the Windows library can be loaded here; the other
/// platforms' builds have to be tried on those systems.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class PlatformBuildTests
{
    /// <summary>Without eos_config.cfg in the pack a build cannot connect to Epic.</summary>
    [GdUnit4.TestCase]
    public void EveryExportPresetShipsTheEosSettings()
    {
        var presets = new ConfigFile();
        Assert.That(presets.Load("res://export_presets.cfg"), Is.EqualTo(Error.Ok));
        int count = 0;
        for (; presets.HasSection($"preset.{count}"); count++)
            Assert.That(presets.GetValue($"preset.{count}", "include_filter", "").AsString(), Does.Contain("eos_config.cfg"),
                presets.GetValue($"preset.{count}", "name", "").AsString());
        Assert.That(count, Is.EqualTo(5));
    }

    /// <summary>The editor's iOS export adds Epic's framework through this plugin.</summary>
    [GdUnit4.TestCase]
    public void IosExportPluginIsEnabled() =>
        Assert.That((string[])ProjectSettings.GetSetting("editor_plugins/enabled"), Does.Contain("res://addons/eos_ios/plugin.cfg"));

    /// <summary>The native library for this computer loads and answers, without contacting Epic.</summary>
    [GdUnit4.TestCase]
    public void NativeLibraryLoads()
    {
        Assert.That(EosPlatform.LoadLibrary(), Is.True);
        Assert.That(VersionInterface.GetVersion().ToString(), Is.Not.Empty);
    }
}
