using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Picking a controller's button pictures and names.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class ControllerGlyphTests
{
    /// <summary>Vendor and product ids pick the closest set.</summary>
    [GdUnit4.TestCase]
    public void VendorAndProductIds()
    {
        (string, int, int, PromptTypes.GlyphSet)[] rows =
        {
            ("Xbox 360 Controller", 0x045E, 0x028E, PromptTypes.GlyphSet.Xbox360), ("Xbox 360 Wireless Receiver", 0x045E, 0x0719, PromptTypes.GlyphSet.Xbox360),
            ("Xbox One Controller", 0x045E, 0x02EA, PromptTypes.GlyphSet.XboxOne), ("Xbox Wireless Controller", 0x045E, 0x0B13, PromptTypes.GlyphSet.XboxSeries),
            ("Xbox Series X Controller", 0x045E, 0x0B12, PromptTypes.GlyphSet.XboxSeries), ("Microsoft Xbox Controller", 0x045E, 0x7777, PromptTypes.GlyphSet.XboxSeries),
            ("DualSense Wireless Controller", 0x054C, 0x0CE6, PromptTypes.GlyphSet.Ps5), ("DualSense Edge", 0x054C, 0x0DF2, PromptTypes.GlyphSet.Ps5),
            ("PS4 Controller", 0x054C, 0x09CC, PromptTypes.GlyphSet.Ps5), ("Nintendo Switch Pro Controller", 0x057E, 0x2009, PromptTypes.GlyphSet.Switch2),
            ("Joy-Con 2 (R)", 0x057E, 0x2066, PromptTypes.GlyphSet.Switch2), ("Logitech F310", 0x046D, 0xC216, PromptTypes.GlyphSet.None),
        };
        foreach (var (name, vendor, product, set) in rows)
            Assert.That(ControllerGlyphCatalog.Detect(name, vendor, product), Is.EqualTo(set), name);
    }

    /// <summary>The name alone picks the set when ids are missing.</summary>
    [GdUnit4.TestCase]
    public void NameAlone()
    {
        var x360 = PromptTypes.GlyphSet.Xbox360; var one = PromptTypes.GlyphSet.XboxOne; var series = PromptTypes.GlyphSet.XboxSeries;
        var ps = PromptTypes.GlyphSet.Ps5; var sw = PromptTypes.GlyphSet.Switch2; var none = PromptTypes.GlyphSet.None;
        (string, PromptTypes.GlyphSet)[] rows =
        {
            ("Xbox 360 Controller", x360), ("Microsoft X-Box 360 pad", x360), ("Xbox One S Controller", one), ("Xbox Series X Controller", series),
            ("XInput Controller", series), ("Sony DualSense Wireless Controller", ps), ("DualShock 4", ps), ("Nintendo Switch 2 Pro Controller", sw),
            ("Joy-Con (L)", sw), ("Retro Series Arcade Stick", none), ("Generic USB Joystick", none), ("", none), ("Xbox One Controller", one),
            ("Microsoft Xbox Phone Pad", series), ("Xbox Zone Controller", series),
        };
        foreach (var (name, set) in rows)
            Assert.That(ControllerGlyphCatalog.Detect(name, 0, 0), Is.EqualTo(set), name);
    }

    /// <summary>Saved styles force their set, and the saved numbers never change.</summary>
    [GdUnit4.TestCase]
    public void SavedStylesForceTheirSet()
    {
        (PromptTypes.GlyphStyle, PromptTypes.GlyphSet)[] rows =
        {
            (PromptTypes.GlyphStyle.Xbox, PromptTypes.GlyphSet.XboxSeries), (PromptTypes.GlyphStyle.PlayStation, PromptTypes.GlyphSet.Ps5),
            (PromptTypes.GlyphStyle.NintendoSwitch, PromptTypes.GlyphSet.Switch2), (PromptTypes.GlyphStyle.Xbox360, PromptTypes.GlyphSet.Xbox360),
            (PromptTypes.GlyphStyle.XboxOne, PromptTypes.GlyphSet.XboxOne), (PromptTypes.GlyphStyle.AutoDetect, PromptTypes.GlyphSet.None),
            (PromptTypes.GlyphStyle.Keyboard, PromptTypes.GlyphSet.None),
        };
        foreach (var (style, set) in rows)
            Assert.That(ControllerGlyphCatalog.ForcedSet(style), Is.EqualTo(set), style.ToString());
        PromptTypes.GlyphStyle[] saved = { PromptTypes.GlyphStyle.AutoDetect, PromptTypes.GlyphStyle.Xbox, PromptTypes.GlyphStyle.PlayStation,
            PromptTypes.GlyphStyle.NintendoSwitch, PromptTypes.GlyphStyle.Keyboard, PromptTypes.GlyphStyle.Xbox360, PromptTypes.GlyphStyle.XboxOne };
        Assert.That(saved.Select(style => (int)style), Is.EqualTo(Enumerable.Range(0, 7)));
    }

    /// <summary>Console feature tags pick their set.</summary>
    [GdUnit4.TestCase]
    public void ConsoleFeatureTags()
    {
        Assert.That(ControllerGlyphCatalog.PlatformSet(tag => tag == "xbox"), Is.EqualTo(PromptTypes.GlyphSet.XboxSeries));
        Assert.That(ControllerGlyphCatalog.PlatformSet(tag => tag == "ps5"), Is.EqualTo(PromptTypes.GlyphSet.Ps5));
        Assert.That(ControllerGlyphCatalog.PlatformSet(tag => tag == "switch2"), Is.EqualTo(PromptTypes.GlyphSet.Switch2));
        Assert.That(ControllerGlyphCatalog.PlatformSet(tag => tag is "windows" or "pc"), Is.EqualTo(PromptTypes.GlyphSet.None));
    }

    /// <summary>Bindings map to the button picture files.</summary>
    [GdUnit4.TestCase]
    public void BindingsMapToButtonFiles()
    {
        string root = ControllerGlyphCatalog.Root;
        var button = PromptTypes.InputKind.ControllerButton;
        var axis = PromptTypes.InputKind.ControllerAxis;
        string At(PromptTypes.GlyphSet set, PromptTypes.InputKind kind, long code, float direction) => ControllerGlyphCatalog.Path(set, kind, (int)code, direction);
        Assert.That(At(PromptTypes.GlyphSet.XboxSeries, button, (long)JoyButton.A, 0), Is.EqualTo(root + "xbox_series/face_south.png"));
        Assert.That(At(PromptTypes.GlyphSet.Xbox360, button, (long)JoyButton.Back, 0), Is.EqualTo(root + "xbox_360/back.png"));
        Assert.That(At(PromptTypes.GlyphSet.Ps5, axis, (long)JoyAxis.TriggerLeft, 1), Is.EqualTo(root + "ps5/trigger_left.png"));
        Assert.That(At(PromptTypes.GlyphSet.Switch2, axis, (long)JoyAxis.LeftY, -1), Is.EqualTo(root + "switch2/stick_left_up.png"));
        Assert.That(At(PromptTypes.GlyphSet.Ps5, button, (long)JoyButton.Guide, 0), Is.Empty);
        Assert.That(At(PromptTypes.GlyphSet.None, button, (long)JoyButton.A, 0), Is.Empty);
        Assert.That(At(PromptTypes.GlyphSet.XboxSeries, PromptTypes.InputKind.Keyboard, (long)Key.Space, 0), Is.Empty);
    }

    /// <summary>Every picture exists at 128 pixels.</summary>
    [GdUnit4.TestCase]
    public void EveryFileExistsAt128Pixels()
    {
        foreach (var set in Enum.GetValues<PromptTypes.GlyphSet>().Where(set => set != PromptTypes.GlyphSet.None))
        {
            string folder = ControllerGlyphCatalog.Root + ControllerGlyphCatalog.Folder(set);
            foreach (string name in ControllerGlyphCatalog.FileNames(set))
            {
                string file = $"{folder}/{name}.png";
                var image = Image.LoadFromFile(ProjectSettings.GlobalizePath(file));
                Assert.That(image, Is.Not.Null, file);
                Assert.That((image.GetWidth(), image.GetHeight()), Is.EqualTo((128, 128)), file);
            }
            for (int button = 0; button <= (int)JoyButton.DpadRight; button++)
            {
                string path = ControllerGlyphCatalog.Path(set, PromptTypes.InputKind.ControllerButton, button, 0);
                if (path.Length > 0)
                    Assert.That(Godot.FileAccess.FileExists(path), Is.True, path);
            }
        }
    }

    /// <summary>USB ids parse from numbers or text.</summary>
    [GdUnit4.TestCase]
    public void UsbIdsParse()
    {
        foreach (var (text, id) in new[] { ("1118", 0x045E), ("1118.0", 0x045E), ("0x054c", 0x054C), (" 1356 ", 0x054C), ("", 0), ("abc", 0), ("-5", 0) })
            Assert.That(ControllerGlyphCatalog.ParseId(text), Is.EqualTo(id), text);
    }

    /// <summary>Markers become pictures or names.</summary>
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

    /// <summary>A recognised name picks its family; unknown ones stay neutral.</summary>
    [GdUnit4.TestCase]
    public void IdentitySelectsFamily()
    {
        var xbox = PromptTypes.ControllerFamily.Xbox; var ps = PromptTypes.ControllerFamily.PlayStation;
        var nintendo = PromptTypes.ControllerFamily.Nintendo; var unknown = PromptTypes.ControllerFamily.Unknown;
        foreach (var (name, family) in new[] { ("Xbox Wireless Controller", xbox), ("Microsoft X-Box 360 pad", xbox), ("XINPUT Controller", xbox),
            ("Sony DualSense Wireless Controller", ps), ("DualShock 4", ps), ("PS5 Controller", ps), ("Nintendo Switch Pro Controller", nintendo),
            ("Joy-Con (L)", nintendo), ("Logitech F310", unknown), ("Generic USB Joystick", unknown), ("", unknown) })
            Assert.That(InputPromptLabels.DetectFamily(name), Is.EqualTo(family), name);
    }

    /// <summary>Labels follow the button's position on each family.</summary>
    [GdUnit4.TestCase]
    public void LabelsFollowPhysicalPositions()
    {
        foreach (var (family, labels) in new (PromptTypes.ControllerFamily, string[])[]
        {
            (PromptTypes.ControllerFamily.Xbox, new[] { "A", "B", "X", "Y" }),
            (PromptTypes.ControllerFamily.PlayStation, new[] { "Cross", "Circle", "Square", "Triangle" }),
            (PromptTypes.ControllerFamily.Nintendo, new[] { "B", "A", "Y", "X" }),
            (PromptTypes.ControllerFamily.Unknown, new[] { "South face", "East face", "West face", "North face" }),
        })
            for (int position = 0; position < 4; position++)
                Assert.That(InputPromptLabels.ButtonLabel(position, family), Is.EqualTo(labels[position]));
    }
}
