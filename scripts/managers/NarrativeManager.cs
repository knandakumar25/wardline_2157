using Godot;
using FileAccess = Godot.FileAccess;
using Dict = Godot.Collections.Dictionary;

namespace Wardline;

/// <summary>
/// Autoload: the narrative data of the current locale, loaded from res://assets/narrative/{locale}.json
/// and falling back to english.
/// </summary>
public partial class NarrativeManager : Node
{
    private const string NarrativeDir = "res://assets/narrative/";
    private const string FallbackLocale = "english";

    /// <summary>The running autoload.</summary>
    public static NarrativeManager Instance { get; private set; }

    private Dict _data = new();

    /// <summary>The loaded locale, for example "english"; empty when nothing loaded.</summary>
    public string LoadedLocale { get; private set; } = "";

    /// <summary>Registers the singleton.</summary>
    public override void _EnterTree() => Instance = this;

    /// <summary>Loads data for the engine's current locale.</summary>
    public override void _Ready() => ReloadForLocale(TranslationServer.GetLocale());

    /// <summary>Clears the singleton.</summary>
    public override void _ExitTree()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>A nested dictionary of the data, or an empty one.</summary>
    private static Dict Child(Dict from, string key) =>
        from.TryGetValue(key, out Variant value) && value.VariantType == Variant.Type.Dictionary ? value.AsGodotDictionary() : new Dict();

    /// <summary>A copy of one level's data, with the translated mission card title and objective.</summary>
    public Dict GetLevel(int levelNumber)
    {
        string key = levelNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Dict result = Child(Child(_data, "levels"), key).Duplicate(true);
        Dict card = Child(Child(_data, "mission_cards"), key);
        if (card.Count > 0)
        {
            result["title"] = Tr(card["title_key"].AsString());
            result["objective"] = Tr(card["objective_key"].AsString());
        }
        return result;
    }

    /// <summary>A list field of a level, or an empty list.</summary>
    private Godot.Collections.Array List(int levelNumber, string key) =>
        GetLevel(levelNumber).TryGetValue(key, out Variant value) ? value.AsGodotArray() : new Godot.Collections.Array();

    /// <summary>One dialogue entry by index, or empty when out of range.</summary>
    public Dict GetDialogue(int levelNumber, int lineIndex)
    {
        Godot.Collections.Array lines = List(levelNumber, "dialogue");
        return lineIndex < 0 || lineIndex >= lines.Count ? new Dict() : lines[lineIndex].AsGodotDictionary();
    }

    /// <summary>Number of dialogue entries of a level.</summary>
    public int GetDialogueCount(int levelNumber) => List(levelNumber, "dialogue").Count;

    /// <summary>The solo monologue entries of a level.</summary>
    public Godot.Collections.Array GetMonologues(int levelNumber) => List(levelNumber, "solo_monologues");

    /// <summary>A story arc by key, for example "act2_arc1".</summary>
    public Dict GetArc(string arcKey) => Child(Child(_data, "acts"), arcKey);

    /// <summary>A text field of a level, or <paramref name="fallback"/>.</summary>
    private string Text(int levelNumber, string key, string fallback = "") =>
        GetLevel(levelNumber).TryGetValue(key, out Variant value) ? value.AsString() : fallback;

    /// <summary>The title of a level.</summary>
    public string GetLevelTitle(int levelNumber) => Text(levelNumber, "title");

    /// <summary>The setting of a level.</summary>
    public string GetLevelSetting(int levelNumber) => Text(levelNumber, "setting");

    /// <summary>The primary objective of a level.</summary>
    public string GetLevelObjective(int levelNumber) => Text(levelNumber, "objective");

    /// <summary>True when the level's dialogue has been authored.</summary>
    public bool IsDialogueReady(int levelNumber) => Text(levelNumber, "dialogue_status", "pending") == "scripted";

    /// <summary>Loads a locale's JSON, after a language change.</summary>
    public void ReloadForLocale(string locale)
    {
        locale = LocaleCatalog.Resolve(locale).Key;
        string path = NarrativeDir + locale + ".json";
        _data = new Dict();
        LoadedLocale = "";
        if (!FileAccess.FileExists(path))
        {
            if (locale == FallbackLocale)
            {
                GD.PushError($"NarrativeManager: Fallback narrative file '{path}' not found. Narrative data unavailable.");
                return;
            }
            GD.PushWarning($"NarrativeManager: No narrative file for locale '{locale}', falling back to '{FallbackLocale}'.");
            path = NarrativeDir + FallbackLocale + ".json";
            locale = FallbackLocale;
        }
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file == null)
        {
            GD.PushError($"NarrativeManager: Could not open '{path}' ({FileAccess.GetOpenError()}).");
            return;
        }
        var json = new Json();
        if (json.Parse(file.GetAsText()) != Error.Ok)
        {
            GD.PushError($"NarrativeManager: JSON parse error in '{path}' at line {json.GetErrorLine()}: {json.GetErrorMessage()}");
            return;
        }
        _data = json.Data.AsGodotDictionary();
        LoadedLocale = locale;
        GD.Print($"NarrativeManager: Loaded narrative for locale '{locale}' ({Child(_data, "levels").Count} levels).");
    }
}
