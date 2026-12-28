using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The launch splash: it holds input, can be skipped after a moment and fades into the menu.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class SplashScreenTests
{
    /// <summary>Frees the splash and the menu.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>Runs frames of a tenth of a second each by calling the splash directly.</summary>
    private static void Run(SplashScreen splash, double seconds)
    {
        for (int i = 0; i < (int)(seconds * 10) + 1; i++)
            splash._Process(0.1);
    }

    /// <summary>An early press is ignored, a later one turns the page, and the last page reveals the menu.</summary>
    [GdUnit4.TestCase]
    public async Task PressesSkipPagesThenTheMenuFadesIn()
    {
        var splash = Load<SplashScreen>("res://scenes/main_menu/splash_screen.tscn");
        splash.SetProcess(false);
        var press = new InputEventKey { Keycode = Key.Enter, Pressed = true };

        splash._Input(press);
        Run(splash, SplashScreen.PageFade);
        Assert.That(splash.Page, Is.EqualTo(0));

        Run(splash, SplashScreen.SkipAfter);
        splash._Input(press);
        Run(splash, SplashScreen.PageFade);
        Assert.That(splash.Page, Is.EqualTo(1));
        Assert.That(splash.Menu, Is.Null);

        Run(splash, SplashScreen.SkipAfter);
        splash._Input(press);
        Run(splash, SplashScreen.PageFade);
        Assert.That(splash.Page, Is.EqualTo(2));
        Assert.That(splash.FindChild("Notices", true, false), Is.InstanceOf<RichTextLabel>());
        Assert.That(((RichTextLabel)splash.FindChild("Notices", true, false)).Text, Does.Contain("Godot Engine"));

        // Scrolling holds the page past its time.
        splash._Input(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true });
        Run(splash, SplashScreen.PageTime);
        Assert.That(splash.Menu, Is.Null);

        splash._Input(press);
        Node menu = Own(splash.Menu);
        Assert.That(menu, Is.Not.Null);
        Assert.That(splash.GetIndex(), Is.GreaterThan(menu.GetIndex()));

        Run(splash, SplashScreen.RevealTime / 2);
        Assert.That(splash.GetChild<Control>(0).Modulate.A, Is.InRange(0.1f, 0.9f));
        Run(splash, SplashScreen.RevealTime);
        await Frames(2);
        Assert.That(GodotObject.IsInstanceValid(splash), Is.False);
        Assert.That(GodotObject.IsInstanceValid(menu), Is.True);
    }

    /// <summary>With no presses at all, the pages leave by themselves and the menu appears.</summary>
    [GdUnit4.TestCase]
    public void PagesAdvanceByThemselves()
    {
        var splash = Load<SplashScreen>("res://scenes/main_menu/splash_screen.tscn");
        splash.SetProcess(false);
        Run(splash, 3 * SplashScreen.PageTime + 2 * SplashScreen.PageFade + 1);
        Assert.That(splash.Menu, Is.Not.Null);
        Own(splash.Menu);
    }
}
