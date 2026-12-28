using System;
using System.Linq;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Project settings, shipped files and scene loading: what must hold before any mission runs.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class ProjectSetupTests
{
    /// <summary>Frees loaded scenes.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A text file's content with Unix line endings.</summary>
    private static string Text(string path) => Godot.FileAccess.GetFileAsString(path).Replace("\r\n", "\n");

    /// <summary>The project is named Wardline 2157 and starts on the splash screen, which leads to the main menu.</summary>
    [GdUnit4.TestCase]
    public void LaunchStartsOnTheSplashScreen()
    {
        Assert.That(ProjectSettings.GetSetting("application/config/name").AsString(), Is.EqualTo("Wardline 2157"));
        Assert.That(ProjectSettings.GetSetting("application/run/main_scene").AsString(), Is.EqualTo("res://scenes/main_menu/splash_screen.tscn"));
        Assert.That(ProjectSettings.GetSetting("autoload/GameManager").AsString(), Is.EqualTo("*res://scripts/managers/GameManager.cs"));
        Assert.That(Root.GetNodeOrNull("GameManager"), Is.Not.Null);
    }

    /// <summary>The briefing has a 3D backdrop, as the menus do, and keeps a slot for the robot portrait.</summary>
    [GdUnit4.TestCase]
    public void BriefingHasA3DBackdropAndAPortraitSlot()
    {
        Node briefing = Load("res://scenes/main_menu/story_intro.tscn");
        Assert.That(briefing.FindChildren("*", "Node3D", true, false), Is.Not.Empty);
        Assert.That(briefing.GetNodeOrNull<TextureRect>("HBoxContainer/RobotPortrait"), Is.Not.Null);
    }

    /// <summary>Every menu, mission and UI scene loads with no 3D nodes and no background photo.</summary>
    [GdUnit4.TestCase]
    public void EveryScreenSceneLoadsWithout3DNodesOrBackgroundPhotos()
    {
        string[] photoNames = { "Background", "BackgroundTexture", "TextureRect2", "TextureRect" };
        foreach (string folder in new[] { "res://scenes/main_menu", "res://scenes/gameplay", "res://scenes/ui" })
            foreach (string file in DirAccess.GetFilesAt(folder).Where(name => name.EndsWith(".tscn")))
            {
                var scene = GD.Load<PackedScene>($"{folder}/{file}");
                Assert.That(scene, Is.Not.Null, file);
                Node instance = scene.Instantiate();
                Assert.That(instance.FindChildren("*", "Node3D", true, false), Is.Empty, file);
                foreach (Node texture in instance.FindChildren("*", "TextureRect", true, false))
                    Assert.That(photoNames, Does.Not.Contain((string)texture.Name), file);
                instance.Free();
            }
    }

    /// <summary>The shared glow environment is additive ACES on a renderer that supports it.</summary>
    [GdUnit4.TestCase]
    public void SharedGlowEnvironment()
    {
        var environment = GD.Load<Godot.Environment>("res://assets/themes/cyber_glow.tres");
        Assert.That(environment, Is.Not.Null);
        Assert.That(environment.GlowEnabled, Is.True);
        Assert.That(environment.GlowBlendMode, Is.EqualTo(Godot.Environment.GlowBlendModeEnum.Additive));
        Assert.That(environment.TonemapMode, Is.EqualTo(Godot.Environment.ToneMapper.Aces));
        Assert.That(environment.GlowHdrThreshold, Is.EqualTo(0.8f).Within(0.001f));
        Assert.That(new[] { "mobile", "forward_plus" }, Does.Contain(ProjectSettings.GetSetting("rendering/renderer/rendering_method").AsString()));
    }

    /// <summary>The player's actions are stored in the project, not only added at runtime.</summary>
    [GdUnit4.TestCase]
    public void PlayerActionsExist()
    {
        foreach (string action in new[] { "attack", "left", "right", "jump", "escape" })
        {
            Assert.That(ProjectSettings.HasSetting("input/" + action), Is.True, action);
            Assert.That(InputMap.HasAction(action), Is.True, action);
        }
    }

    /// <summary>Attack answers to F and the controller's X button, and to no other common key.</summary>
    [GdUnit4.TestCase]
    public void AttackDefaults()
    {
        var events = ProjectSettings.GetSetting("input/attack").AsGodotDictionary()["events"].AsGodotArray();
        var keyboard = new InputEventKey { PhysicalKeycode = Key.F, Pressed = true };
        var controller = new InputEventJoypadButton { ButtonIndex = JoyButton.X, Pressed = true };
        var bindings = events.Select(entry => entry.As<InputEvent>()).ToArray();
        Assert.That(bindings.Any(binding => binding.IsMatch(keyboard)), Is.True);
        Assert.That(bindings.Any(binding => binding.IsMatch(controller)), Is.True);
        // The controller evaluates this query for every pressed key except F.
        foreach (Key code in new[] { Key.Q, Key.Shift, Key.C, Key.Escape })
            Assert.That(new InputEventKey { PhysicalKeycode = code, Keycode = code, Pressed = true }.IsActionPressed("attack"), Is.False, code.ToString());
    }

    /// <summary>Speech plays on a Voice bus that feeds SFX, so the volume settings still control it.</summary>
    [GdUnit4.TestCase]
    public void VoiceBusFeedsSfxThroughALimiter()
    {
        int index = AudioServer.GetBusIndex("Voice");
        Assert.That(index, Is.GreaterThanOrEqualTo(0));
        Assert.That(AudioServer.GetBusSend(index).ToString(), Is.EqualTo("SFX"));
        Assert.That(AudioServer.GetBusEffectCount(index), Is.GreaterThanOrEqualTo(1));
        var limiter = AudioServer.GetBusEffect(index, 0) as AudioEffectHardLimiter;
        Assert.That(limiter, Is.Not.Null);
        Assert.That(AudioServer.IsBusEffectEnabled(index, 0), Is.True);
        // Exactly -1 dB: voice_gain.py CEILING_DBTP assumes it.
        Assert.That(limiter.CeilingDb, Is.EqualTo(-1.0f).Within(0.001f));
    }

    /// <summary>The voice gain table is readable through Godot's file system.</summary>
    [GdUnit4.TestCase]
    public void VoiceGainTableImports()
    {
        var table = Json.ParseString(Text("res://assets/audio/voice_gain.json"));
        Assert.That(table.VariantType, Is.EqualTo(Variant.Type.Dictionary));
        // Guards only against a truncated file; the exact set is checked in VoiceGainTests.
        Assert.That(table.AsGodotDictionary()["files"].AsGodotDictionary().Count, Is.GreaterThan(90));
    }

    /// <summary>The licence notices name Godot, the Epic SDK and every font, and the export ships them.</summary>
    [GdUnit4.TestCase]
    public void LicenceNoticesAreCurrentAndShipped()
    {
        string notices = Text("res://THIRD_PARTY_NOTICES.txt");
        Assert.That(notices, Does.Contain(Engine.GetLicenseText().Replace("\r\n", "\n").Trim()));
        Assert.That(notices, Does.Contain("Epic Online Services SDK"));
        Assert.That(notices, Does.Contain("SIL OPEN FONT LICENSE Version 1.1"));
        foreach (string file in DirAccess.GetFilesAt("res://assets/fonts").Where(name => name.EndsWith(".ttf") || name.EndsWith(".otf")))
            Assert.That(notices, Does.Contain(file.GetBaseName() + ": "), file);
        Assert.That(Text("res://export.ps1"), Does.Contain("THIRD_PARTY_NOTICES.txt"));
        // The splash screen reads the notices inside the game, so every preset must pack them.
        var presets = new ConfigFile();
        Assert.That(presets.Load("res://export_presets.cfg"), Is.EqualTo(Error.Ok));
        foreach (string section in presets.GetSections().Where(name => name.StartsWith("preset.") && !name.EndsWith(".options")))
            Assert.That(presets.GetValue(section, "include_filter").AsString(), Does.Contain("THIRD_PARTY_NOTICES.txt"), section);
    }
}
