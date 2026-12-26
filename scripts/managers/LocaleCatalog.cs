using System;
using System.Collections.Generic;
using System.Linq;

namespace Wardline;

/// <summary>
/// Stable language identities shared by Settings, fonts and narrative data; never persisted as
/// operative IDs.
/// </summary>
public static class LocaleCatalog
{
    /// <summary>Catalog column, Godot ISO locale, selector label, layout direction and font.</summary>
    public sealed record Language(string Key, string Iso, string DisplayName, bool Rtl = false, string Font = "NotoSans-Regular.ttf");

    /// <summary>The seventeen languages, in catalog order.</summary>
    public static readonly IReadOnlyList<Language> All = new Language[]
    {
        new("english", "en", "English"),
        new("spanish", "es", "Spanish (Español)"),
        new("eurofrench", "fr", "French (Français)"),
        new("brazilianportuguese", "pt_BR", "Portuguese (Português)"),
        new("german", "de", "German (Deutsch)"),
        new("italian", "it", "Italian (Italiano)"),
        new("polish", "pl", "Polish (Polski)"),
        new("arabic", "ar", "Arabic (العربية)", true, "Cairo.ttf"),
        new("turkish", "tr", "Turkish (Türkçe)"),
        new("japanese", "ja", "Japanese (日本語)", false, "NotoSansCJKjp-Regular.otf"),
        new("korean", "ko", "Korean (한국어)", false, "NotoSansCJKkr-Regular.otf"),
        new("mandarin", "zh_CN", "Simplified Chinese (简体中文)", false, "NotoSansCJKsc-Regular.otf"),
        new("hebrew", "he", "Hebrew (עברית)", true, "NotoSansHebrew.ttf"),
        new("traditionalchinese", "zh_TW", "Traditional Chinese (繁體中文)", false, "NotoSansCJKtc-Regular.otf"),
        new("indonesian", "id", "Indonesian (Bahasa Indonesia)"),
        new("vietnamese", "vi", "Vietnamese (Tiếng Việt)"),
        new("thai", "th", "Thai (ไทย)", false, "NotoSansThai.ttf"),
    };

    /// <summary>Normalizes legacy names and ISO, script and region aliases; unknown locales become English.</summary>
    public static Language Resolve(string locale)
    {
        string value = (locale ?? "").Trim().Replace("-", "_").ToLowerInvariant();
        Language exact = All.FirstOrDefault(language => value == language.Key || value == language.Iso.ToLowerInvariant());
        if (exact != null)
            return exact;
        if (value == "french")
            return All[2];
        if (value == "portuguese")
            return All[3];
        string code = value.Split('_')[0];
        bool Has(string part) => value.Contains(part, StringComparison.Ordinal);
        if (code == "zh")
        {
            // A stated script wins over the region: zh_Hans_HK is Simplified.
            bool traditional = Has("hant") || (!Has("hans") && (Has("tw") || Has("hk") || Has("mo")));
            return traditional ? All[13] : All[11];
        }
        if (code == "iw")
            return All[12];
        if (code == "in")
            return All[14];
        return All.FirstOrDefault(language => code == language.Iso.Split('_')[0]) ?? All[0];
    }
}
