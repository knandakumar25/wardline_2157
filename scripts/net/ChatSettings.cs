using Godot;

namespace Wardline;

/// <summary>
/// This computer's chat choices. The birth year stays here: games send the server only whether chat is allowed.
/// </summary>
public sealed class ChatSettings
{
    /// <summary>Where the choices are kept, or null to keep them in memory only.</summary>
    public string Path;

    /// <summary>False turns all chat off, both ways.</summary>
    public bool On = true;

    /// <summary>True once the player turns voice on; off until then.</summary>
    public bool Voice;

    /// <summary>The year the player gave, or 0 for no answer.</summary>
    public int BirthYear;

    /// <summary>True when the player's answer allows chat.</summary>
    public bool MayChat => ChatRules.MayChat(BirthYear, System.DateTime.Now.Year);

    /// <summary>The saved choices, or the defaults: chat on, age unknown.</summary>
    public static ChatSettings Load(string path = "user://chat.cfg")
    {
        var settings = new ChatSettings { Path = path };
        var file = new ConfigFile();
        if (file.Load(path) == Error.Ok)
        {
            settings.On = file.GetValue("chat", "on", true).AsBool();
            settings.Voice = file.GetValue("chat", "voice", false).AsBool();
            settings.BirthYear = file.GetValue("chat", "birth_year", 0).AsInt32();
        }
        return settings;
    }

    /// <summary>Writes the choices, if they are kept anywhere.</summary>
    public void Save()
    {
        if (Path == null)
            return;
        var file = new ConfigFile();
        file.SetValue("chat", "on", On);
        file.SetValue("chat", "voice", Voice);
        file.SetValue("chat", "birth_year", BirthYear);
        if (file.Save(Path) != Error.Ok)
            GD.PushError("Online: the chat choices could not be saved.");
    }
}
