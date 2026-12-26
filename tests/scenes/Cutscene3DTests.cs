using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Every campaign cutscene gets a 3D picture that follows its subtitles. Framing is not judged here.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class Cutscene3DTests
{
    /// <summary>Removes what a case added.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>The overlay keeps its subtitles; its painting is hidden and a speaker gets a close shot.</summary>
    [GdUnit4.TestCase]
    public async Task EveryCutsceneGetsAThreeDimensionalPicture()
    {
        var types = typeof(Cutscene3D).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(CanvasLayer))
            && (t.Name.EndsWith("Intro") || t.Name.EndsWith("Aftermath") || t.Name is "TokyoRemembers" or "ActIIOpening")).ToArray();
        Assert.That(types.Length, Is.EqualTo(22));
        foreach (System.Type type in types)
        {
            var overlay = (CanvasLayer)System.Activator.CreateInstance(type);
            Root.AddChild(overlay);
            Cutscene3D view = Cutscene3D.Dress(overlay) ?? overlay.GetNodeOrNull<Cutscene3D>("Stage3D");
            Assert.That(view, Is.Not.Null, type.Name);
            if (overlay.GetNodeOrNull<CanvasItem>("Stage") is { } painted)
                Assert.That(painted.Visible, Is.False, type.Name);
            var subtitle = (Label)overlay.FindChild("Subtitle", true, false);
            subtitle.Text = "KAITO: We hold the line.";
            view._Process(0.1);
            Assert.That(view.Speaker, Is.EqualTo("KAITO"), type.Name);
            subtitle.Text = "AXIOM-7: Status.";
            view._Process(0.1);
            Assert.That(view.Speaker, Is.Empty, type.Name);
            overlay.Free();
            await Frames();
        }
    }
}
