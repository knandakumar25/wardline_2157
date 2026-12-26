#if TOOLS
using System;

namespace Wardline;

/// <summary>The text changes of <see cref="EosAndroidExportPlugin"/>, kept apart so they can be tested.</summary>
public static class EosAndroidSetup
{
    private const string DesugarLibrary = "com.android.tools:desugar_jdk_libs:2.0.3";

    /// <summary>
    /// Gradle dependencies of Epic's Java code, with the versions the removed EOSG add-on used.
    /// </summary>
    public static readonly string[] Dependencies =
    {
        "androidx.appcompat:appcompat:1.5.1",
        "androidx.constraintlayout:constraintlayout:2.1.4",
        "androidx.security:security-crypto:1.0.0",
        "androidx.browser:browser:1.4.0",
        "androidx.webkit:webkit:1.7.0",
    };

    /// <summary>
    /// Returns build.gradle with core library desugaring on, which Epic's AAR requires. The text is
    /// returned unchanged when it is already on, and null when the blocks to extend are not found.
    /// </summary>
    public static string EnableDesugaring(string gradle)
    {
        if (!gradle.Contains("coreLibraryDesugaringEnabled"))
            gradle = InsertAfterLine(gradle, "compileOptions {", "        coreLibraryDesugaringEnabled true");
        if (gradle != null && !gradle.Contains("coreLibraryDesugaring "))
            gradle = InsertAfterLine(gradle, "\ndependencies {", $"    coreLibraryDesugaring \"{DesugarLibrary}\"");
        return gradle;
    }

    /// <summary>The resource naming the URL scheme of Epic's login page: eos.&lt;client id&gt;.</summary>
    public static string SchemeResource(string clientId) =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<resources>\n" +
        $"\t<string name=\"eos_login_protocol_scheme\" translatable=\"false\">eos.{System.Security.SecurityElement.Escape(clientId.ToLowerInvariant())}</string>\n" +
        "</resources>\n";

    /// <summary>Inserts a line after the line holding <paramref name="anchor"/>; null when there is none.</summary>
    private static string InsertAfterLine(string text, string anchor, string line)
    {
        int at = text.IndexOf(anchor, StringComparison.Ordinal);
        int end = at < 0 ? -1 : text.IndexOf('\n', at + anchor.Length);
        return end < 0 ? null : text.Insert(end + 1, line + "\n");
    }
}
#endif
