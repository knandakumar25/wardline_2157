using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Shared locale service (autoload). Changes presentation only, without replacing scenes or touching
/// speech players.
/// </summary>
public partial class LocaleService : Node
{
    /// <summary>Raised after fonts and narrative have changed; listeners refresh text without replaying events.</summary>
    [Signal] public delegate void LanguageChangedEventHandler(string catalogName);

    private const string AliasPath = "res://assets/translations/source_aliases.json";
    private static Godot.Collections.Dictionary _aliases;

    /// <summary>The autoload.</summary>
    public static LocaleService Instance { get; private set; }

    /// <inheritdoc/>
    public override void _EnterTree() => Instance = this;

    /// <summary>Reviewed English-source aliases (source text to alias text), loaded once.</summary>
    private static Godot.Collections.Dictionary SourceAliases()
    {
        if (_aliases != null)
            return _aliases;
        _aliases = new Godot.Collections.Dictionary();
        if (Godot.FileAccess.FileExists(AliasPath))
        {
            Variant parsed = Json.ParseString(Godot.FileAccess.GetFileAsString(AliasPath));
            if (parsed.VariantType == Variant.Type.Dictionary)
                _aliases = parsed.AsGodotDictionary();
        }
        return _aliases;
    }

    /// <summary>
    /// Adds available translations as native English-source aliases so static labels refresh in place.
    /// Imported translations may be immutable, so the aliases go in a separate one.
    /// </summary>
    public static void RegisterSourceAliases(Translation translation)
    {
        var aliases = new Translation { Locale = Iso(translation.Locale) };
        foreach (var (key, source) in SourceAliases())
        {
            string value = translation.GetMessage(source.AsString());
            if (value.StripEdges().Length > 0 && translation.GetMessage(key.AsString()).IsEmpty)
                aliases.AddMessage(key.AsString(), value);
        }
        TranslationServer.AddTranslation(aliases);
    }

    /// <summary>The language selector contents used by Settings (display name to key).</summary>
    public static Godot.Collections.Dictionary GetLanguages()
    {
        var result = new Godot.Collections.Dictionary();
        foreach (var language in LocaleCatalog.All)
            result[language.DisplayName] = language.Key;
        return result;
    }

    /// <summary>The narrative/catalog filename for a legacy or ISO locale.</summary>
    public static string Canonical(string locale) => LocaleCatalog.Resolve(locale).Key;

    /// <summary>The ISO alias used by Godot's text shaping and translation matching.</summary>
    public static string Iso(string locale) => LocaleCatalog.Resolve(locale).Iso;

    /// <summary>The bundled font for a language.</summary>
    public static string FontPath(string locale) => "res://assets/fonts/" + LocaleCatalog.Resolve(locale).Font;

    /// <summary>Whether the language reads right to left.</summary>
    public static bool IsRtl(string locale) => LocaleCatalog.Resolve(locale).Rtl;

    /// <summary>Applies locale, fonts and narrative in place. Audio position and campaign state are untouched.</summary>
    public void ApplyLocale(string locale)
    {
        var language = LocaleCatalog.Resolve(locale);
        TranslationServer.SetLocale(language.Iso);
        if (!IsInsideTree())
            return;
        Global.Instance?.UpdateFontForLocale(language.Key);
        NarrativeManager.Instance?.ReloadForLocale(language.Key);
        Global.Instance?.UpdatePromptText();
        // Port bridge: WildfireText is still GDScript. Call it directly once it is ported.
        GD.Load<GDScript>("res://scripts/gameplay/wildfire_text.gd").Call("refresh_bindings");
        EmitSignal(SignalName.LanguageChanged, language.Key);
    }
}
