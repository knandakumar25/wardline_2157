using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using Godot;
using System.IO;

namespace AxiomForce.Tests;

/// <summary>
/// Controller button images: which set a controller gets, which file a binding draws, that every
/// file exists at 128x128, and how image markers become BBCode or plain text. No engine objects needed.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class ControllerGlyphCatalogTests
{
    [GdUnit4.TestCase("Xbox 360 Controller", 0x045E, 0x028E, PromptTypes.GlyphSet.Xbox360)]
    [GdUnit4.TestCase("Xbox 360 Wireless Receiver", 0x045E, 0x0719, PromptTypes.GlyphSet.Xbox360)]
    [GdUnit4.TestCase("Xbox One Controller", 0x045E, 0x02EA, PromptTypes.GlyphSet.XboxOne)]
    [GdUnit4.TestCase("Xbox Wireless Controller", 0x045E, 0x0B13, PromptTypes.GlyphSet.XboxSeries)]
    [GdUnit4.TestCase("Xbox Series X Controller", 0x045E, 0x0B12, PromptTypes.GlyphSet.XboxSeries)]
    [GdUnit4.TestCase("Microsoft Xbox Controller", 0x045E, 0x7777, PromptTypes.GlyphSet.XboxSeries)]
    [GdUnit4.TestCase("DualSense Wireless Controller", 0x054C, 0x0CE6, PromptTypes.GlyphSet.Ps5)]
    [GdUnit4.TestCase("DualSense Edge", 0x054C, 0x0DF2, PromptTypes.GlyphSet.Ps5)]
    [GdUnit4.TestCase("PS4 Controller", 0x054C, 0x09CC, PromptTypes.GlyphSet.Ps5)]
    [GdUnit4.TestCase("Nintendo Switch Pro Controller", 0x057E, 0x2009, PromptTypes.GlyphSet.Switch2)]
    [GdUnit4.TestCase("Joy-Con 2 (R)", 0x057E, 0x2066, PromptTypes.GlyphSet.Switch2)]
    [GdUnit4.TestCase("Logitech F310", 0x046D, 0xC216, PromptTypes.GlyphSet.None)]
    /// <summary>USB IDs choose the closest set; DualShock 4 shows PS5 and every Nintendo pad shows Switch 2.</summary>
    public void VendorAndProductIdsPickTheClosestSet(string name, int vendor, int product, PromptTypes.GlyphSet expected) =>
        Assert.That(ControllerGlyphCatalog.Detect(name, vendor, product), Is.EqualTo(expected));

    [GdUnit4.TestCase("Xbox 360 Controller", PromptTypes.GlyphSet.Xbox360)]
    [GdUnit4.TestCase("Microsoft X-Box 360 pad", PromptTypes.GlyphSet.Xbox360)]
    [GdUnit4.TestCase("Xbox One S Controller", PromptTypes.GlyphSet.XboxOne)]
    [GdUnit4.TestCase("Xbox Series X Controller", PromptTypes.GlyphSet.XboxSeries)]
    [GdUnit4.TestCase("XInput Controller", PromptTypes.GlyphSet.XboxSeries)]
    [GdUnit4.TestCase("Sony DualSense Wireless Controller", PromptTypes.GlyphSet.Ps5)]
    [GdUnit4.TestCase("DualShock 4", PromptTypes.GlyphSet.Ps5)]
    [GdUnit4.TestCase("Nintendo Switch 2 Pro Controller", PromptTypes.GlyphSet.Switch2)]
    [GdUnit4.TestCase("Joy-Con (L)", PromptTypes.GlyphSet.Switch2)]
    [GdUnit4.TestCase("Retro Series Arcade Stick", PromptTypes.GlyphSet.None)]
    [GdUnit4.TestCase("Generic USB Joystick", PromptTypes.GlyphSet.None)]
    [GdUnit4.TestCase("", PromptTypes.GlyphSet.None)]
    /// <summary>Without USB IDs the reported name decides; unknown pads, and "Series" on other brands, keep text.</summary>
    public void NameAloneSelectsTheSetWhenIdsAreMissing(string name, PromptTypes.GlyphSet expected) =>
        Assert.That(ControllerGlyphCatalog.Detect(name, 0, 0), Is.EqualTo(expected));

    [GdUnit4.TestCase(PromptTypes.GlyphStyle.Xbox, PromptTypes.GlyphSet.XboxSeries)]
    [GdUnit4.TestCase(PromptTypes.GlyphStyle.PlayStation, PromptTypes.GlyphSet.Ps5)]
    [GdUnit4.TestCase(PromptTypes.GlyphStyle.NintendoSwitch, PromptTypes.GlyphSet.Switch2)]
    [GdUnit4.TestCase(PromptTypes.GlyphStyle.Xbox360, PromptTypes.GlyphSet.Xbox360)]
    [GdUnit4.TestCase(PromptTypes.GlyphStyle.XboxOne, PromptTypes.GlyphSet.XboxOne)]
    /// <summary>Saved style numbers 1-3 keep loading and now mean the newest consoles; 5 and 6 were appended.</summary>
    public void SavedStylesForceTheirSet(PromptTypes.GlyphStyle style, PromptTypes.GlyphSet expected) =>
        Assert.That(ControllerGlyphCatalog.ForcedSet(style), Is.EqualTo(expected));

    /// <summary>Automatic and Keyboard force nothing, and the saved numbers of the original five styles never change.</summary>
    [GdUnit4.TestCase]
    public void AutomaticAndKeyboardForceNoSetAndOldNumbersAreStable()
    {
        Assert.That(ControllerGlyphCatalog.ForcedSet(PromptTypes.GlyphStyle.AutoDetect), Is.EqualTo(PromptTypes.GlyphSet.None));
        Assert.That(ControllerGlyphCatalog.ForcedSet(PromptTypes.GlyphStyle.Keyboard), Is.EqualTo(PromptTypes.GlyphSet.None));
        Assert.That(new[] { (int)PromptTypes.GlyphStyle.AutoDetect, (int)PromptTypes.GlyphStyle.Xbox, (int)PromptTypes.GlyphStyle.PlayStation,
            (int)PromptTypes.GlyphStyle.NintendoSwitch, (int)PromptTypes.GlyphStyle.Keyboard, (int)PromptTypes.GlyphStyle.Xbox360,
            (int)PromptTypes.GlyphStyle.XboxOne }, Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5, 6 }));
    }

    /// <summary>Console export feature tags pick their set; a desktop build picks none.</summary>
    [GdUnit4.TestCase]
    public void ConsoleFeatureTagsPickTheirSet()
    {
        Assert.That(ControllerGlyphCatalog.PlatformSet(f => f == "xbox"), Is.EqualTo(PromptTypes.GlyphSet.XboxSeries));
        Assert.That(ControllerGlyphCatalog.PlatformSet(f => f == "ps5"), Is.EqualTo(PromptTypes.GlyphSet.Ps5));
        Assert.That(ControllerGlyphCatalog.PlatformSet(f => f == "switch2"), Is.EqualTo(PromptTypes.GlyphSet.Switch2));
        Assert.That(ControllerGlyphCatalog.PlatformSet(f => f is "windows" or "pc"), Is.EqualTo(PromptTypes.GlyphSet.None));
    }

    /// <summary>Bindings map to the right files; keyboard input and unknown pads get no image.</summary>
    [GdUnit4.TestCase]
    public void BindingsMapToButtonFiles()
    {
        string root = ControllerGlyphCatalog.Root;
        Assert.That(ControllerGlyphCatalog.Path(PromptTypes.GlyphSet.XboxSeries, PromptTypes.InputKind.ControllerButton, (int)JoyButton.A, 0),
            Is.EqualTo(root + "xbox_series/face_south.png"));
        Assert.That(ControllerGlyphCatalog.Path(PromptTypes.GlyphSet.Xbox360, PromptTypes.InputKind.ControllerButton, (int)JoyButton.Back, 0),
            Is.EqualTo(root + "xbox_360/back.png"));
        Assert.That(ControllerGlyphCatalog.Path(PromptTypes.GlyphSet.Ps5, PromptTypes.InputKind.ControllerAxis, (int)JoyAxis.TriggerLeft, 1),
            Is.EqualTo(root + "ps5/trigger_left.png"));
        Assert.That(ControllerGlyphCatalog.Path(PromptTypes.GlyphSet.Switch2, PromptTypes.InputKind.ControllerAxis, (int)JoyAxis.LeftY, -1),
            Is.EqualTo(root + "switch2/stick_left_up.png"));
        Assert.That(ControllerGlyphCatalog.Path(PromptTypes.GlyphSet.Ps5, PromptTypes.InputKind.ControllerButton, (int)JoyButton.Guide, 0), Is.Empty);
        Assert.That(ControllerGlyphCatalog.Path(PromptTypes.GlyphSet.None, PromptTypes.InputKind.ControllerButton, (int)JoyButton.A, 0), Is.Empty);
        Assert.That(ControllerGlyphCatalog.Path(PromptTypes.GlyphSet.XboxSeries, PromptTypes.InputKind.Keyboard, (int)Key.Space, 0), Is.Empty);
    }

    [GdUnit4.TestCase(PromptTypes.GlyphSet.Xbox360)]
    [GdUnit4.TestCase(PromptTypes.GlyphSet.XboxOne)]
    [GdUnit4.TestCase(PromptTypes.GlyphSet.XboxSeries)]
    [GdUnit4.TestCase(PromptTypes.GlyphSet.Ps5)]
    [GdUnit4.TestCase(PromptTypes.GlyphSet.Switch2)]
    /// <summary>Every file a set names exists as a 128x128 PNG, and every mapped binding resolves to one of them.</summary>
    public void EveryFileExistsAt128Pixels(PromptTypes.GlyphSet set)
    {
        string folder = Path.Combine(ProjectRoot(), "assets", "ui", "input_prompts", ControllerGlyphCatalog.Folder(set)!);
        foreach (string name in ControllerGlyphCatalog.FileNames(set))
        {
            string file = Path.Combine(folder, name + ".png");
            Assert.That(File.Exists(file), Is.True, file);
            var (width, height) = PngSize(file);
            Assert.That((width, height), Is.EqualTo((128, 128)), file);
        }
        for (int button = 0; button <= (int)JoyButton.DpadRight; button++)
        {
            string? path = ControllerGlyphCatalog.Path(set, PromptTypes.InputKind.ControllerButton, button, 0);
            if (path.Length > 0) Assert.That(File.Exists(Path.Combine(ProjectRoot(), path.Substring("res://".Length))), Is.True, path);
        }
    }

    [GdUnit4.TestCase("1118", 0x045E)]
    [GdUnit4.TestCase("1118.0", 0x045E)]
    [GdUnit4.TestCase("0x054c", 0x054C)]
    [GdUnit4.TestCase(" 1356 ", 0x054C)]
    [GdUnit4.TestCase("", 0)]
    [GdUnit4.TestCase("abc", 0)]
    [GdUnit4.TestCase("-5", 0)]
    /// <summary>USB IDs reported as numbers, decimal text or 0x-hex all read the same; junk reads as 0 (review ir-M6).</summary>
    public void UsbIdsParseFromNumbersOrText(string text, int expected) =>
        Assert.That(ControllerGlyphCatalog.ParseId(text), Is.EqualTo(expected));

    [GdUnit4.TestCase("Xbox One Controller", PromptTypes.GlyphSet.XboxOne)]
    [GdUnit4.TestCase("Microsoft Xbox Phone Pad", PromptTypes.GlyphSet.XboxSeries)]
    [GdUnit4.TestCase("Xbox Zone Controller", PromptTypes.GlyphSet.XboxSeries)]
    /// <summary>"One" only counts as a whole word, so "phone" or "zone" in a name is not an Xbox One (review ir-N5).</summary>
    public void XboxOneNeedsTheWholeWord(string name, PromptTypes.GlyphSet expected) =>
        Assert.That(ControllerGlyphCatalog.Detect(name, 0, 0), Is.EqualTo(expected));

    /// <summary>Markers become images in BBCode and names in plain text; surrounding brackets are escaped.</summary>
    [GdUnit4.TestCase]
    public void MarkersBecomeImagesOrNames()
    {
        string marked = "Jump: [ " + InputGlyphText.Mark("res://a.png", "A") + " / Space ]";
        Assert.That(InputGlyphText.HasImage(marked), Is.True);
        Assert.That(InputGlyphText.ToPlain(marked), Is.EqualTo("Jump: [ A / Space ]"));
        Assert.That(InputGlyphText.ToBbcode(marked, 20), Is.EqualTo("Jump: [lb] [img height=20]res://a.png[/img] / Space [rb]"));
        Assert.That(InputGlyphText.ToPlain("plain"), Is.EqualTo("plain"));
        Assert.That(InputGlyphText.HasImage("plain"), Is.False);
    }

    /// <summary>Finds the repository root (the folder with project.godot) above the test output folder.</summary>
    private static string ProjectRoot()
    {
        var dir = new DirectoryInfo(Godot.ProjectSettings.GlobalizePath("res://"));
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "project.godot"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null, "project.godot not found above the test folder");
        return dir!.FullName;
    }

    /// <summary>Reads a PNG's width and height from its IHDR chunk (bytes 16-23, big-endian).</summary>
    private static (int, int) PngSize(string file)
    {
        byte[] head = new byte[24];
        using (var stream = File.OpenRead(file)) stream.ReadExactly(head);
        int Read(int at) => (head[at] << 24) | (head[at + 1] << 16) | (head[at + 2] << 8) | head[at + 3];
        return (Read(16), Read(20));
    }
}
