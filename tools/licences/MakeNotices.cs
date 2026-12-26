using System.Collections.Generic;
using Godot;
using FileAccess = Godot.FileAccess;

namespace Wardline;

/// <summary>
/// Writes THIRD_PARTY_NOTICES.txt at the project root: the licence notices that must travel with the game.
/// export.ps1 copies that file beside the exported executable. Run again after upgrading Godot, a shipped
/// add-on or a font (build first):
/// <c>godot --headless --path . -s res://tools/licences/MakeNotices.cs</c>.
/// Exits with code 1, writing nothing, when a source licence file or a font's copyright line is missing.
/// </summary>
public partial class MakeNotices : SceneTree
{
    private const string Output = "res://THIRD_PARTY_NOTICES.txt";

    /// <summary>Folder of the game's fonts; all are under the SIL Open Font License.</summary>
    private const string FontDir = "res://assets/fonts";

    /// <summary>Full text of the SIL Open Font License 1.1, taken from the Noto CJK licence file.</summary>
    private const string OflText = "res://assets/fonts/NotoSansCJK-LICENSE.txt";

    /// <summary>Licence files of shipped add-ons and their bundled assets.</summary>
    private static readonly (string Heading, string Path)[] Files =
    {
        ("gohud", "res://addons/gohud/LICENSE"),
        ("gohud: third-party notices", "res://addons/gohud/THIRD_PARTY_NOTICES.md"),
        ("Cinzel font (bundled with gohud)", "res://addons/gohud/assets/fonts/cinzel/OFL.txt"),
        ("Roboto font (bundled with gohud)", "res://addons/gohud/assets/fonts/roboto/OFL.txt"),
        ("Phantom Camera", "res://addons/phantom_camera/LICENSE"),
    };

    /// <summary>Set when a source is missing, so that a partial file is never written.</summary>
    private bool _failed;

    /// <summary>Builds the whole document, writes it and quits.</summary>
    public override void _Initialize()
    {
        var parts = new List<string>
        {
            "Wardline 2157: third-party notices",
            "This game includes the software and fonts listed below, under the licences shown.",
            Heading("Godot Engine") + Engine.GetLicenseText(),
            Heading("Components inside Godot Engine") + GodotComponents(),
        };
        foreach (var (heading, path) in Files)
            parts.Add(Heading(heading) + Read(path));
        parts.Add(Heading("Epic Online Services SDK")
            + "Epic Online Services SDK (c) Epic Games, Inc. Used under the Epic Online Services terms.");
        parts.Add(Heading("Fonts (SIL Open Font License 1.1)") + FontCopyrights() + "\n\n" + Read(OflText));
        if (!_failed)
        {
            using var file = FileAccess.Open(Output, FileAccess.ModeFlags.Write);
            file.StoreString(string.Join("\n\n", parts) + "\n");
        }
        Quit(_failed ? 1 : 0);
    }

    /// <summary>A section title with a rule above it.</summary>
    private static string Heading(string title) => $"{new string('=', 72)}\n{title}\n\n";

    /// <summary>The text of a licence file; marks the run as failed when it is missing or empty.</summary>
    private string Read(string path)
    {
        string text = FileAccess.GetFileAsString(path).StripEdges();
        if (text.Length == 0)
        {
            GD.PushError("Missing licence file: " + path);
            _failed = true;
        }
        return text;
    }

    /// <summary>Copyright holders of every component compiled into Godot, followed by the full licence texts.</summary>
    private static string GodotComponents()
    {
        var lines = new List<string>();
        foreach (Godot.Collections.Dictionary component in Engine.GetCopyrightInfo())
        {
            lines.Add(component["name"].AsString());
            foreach (Variant entry in component["parts"].AsGodotArray())
            {
                var part = entry.AsGodotDictionary();
                foreach (string holder in part["copyright"].AsStringArray())
                    lines.Add("  (c) " + holder);
                lines.Add("  Licence: " + part["license"].AsString());
            }
        }
        foreach (var (name, text) in Engine.GetLicenseInfo())
            lines.Add($"\n--- {name} ---\n{text}");
        return string.Join("\n", lines);
    }

    /// <summary>One line per game font with the copyright notice stored inside the font file.</summary>
    private string FontCopyrights()
    {
        var lines = new List<string>();
        foreach (string file in DirAccess.GetFilesAt(FontDir))
        {
            if (file.GetExtension() is not ("ttf" or "otf"))
                continue;
            string holder = "";
            foreach (var (_, entries) in GD.Load<Font>(FontDir.PathJoin(file)).GetOtNameStrings())
                if (entries.AsGodotDictionary().TryGetValue("copyright", out Variant copyright))
                    holder = copyright.AsString();
            if (holder.Length == 0)
            {
                GD.PushError("No copyright line in font: " + file);
                _failed = true;
            }
            lines.Add($"{file.GetBaseName()}: {holder}");
        }
        return string.Join("\n", lines);
    }
}
