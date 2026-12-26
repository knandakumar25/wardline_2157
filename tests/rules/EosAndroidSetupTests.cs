using NUnit.Framework;

namespace Wardline;

/// <summary>The text changes the Android export plugin makes to Godot's build template.</summary>
[GdUnit4.TestSuite]
public class EosAndroidSetupTests
{
    private const string Gradle = "android {\n    compileOptions {\n        x 1\n    }\n}\n\ndependencies {\n}\n";

    /// <summary>Desugaring is added once, to both blocks, and not repeated.</summary>
    [GdUnit4.TestCase]
    public void DesugaringIsAddedOnce()
    {
        string patched = EosAndroidSetup.EnableDesugaring(Gradle);
        Assert.That(patched, Does.Contain("compileOptions {\n        coreLibraryDesugaringEnabled true\n"));
        Assert.That(patched, Does.Contain("dependencies {\n    coreLibraryDesugaring \"com.android.tools:desugar_jdk_libs:"));
        Assert.That(EosAndroidSetup.EnableDesugaring(patched), Is.EqualTo(patched));
        Assert.That(EosAndroidSetup.EnableDesugaring("android {\n}\n"), Is.Null);
    }

    /// <summary>The scheme is eos.&lt;client id&gt; in lower case.</summary>
    [GdUnit4.TestCase]
    public void SchemeUsesTheClientId() =>
        Assert.That(EosAndroidSetup.SchemeResource("AbC1"), Does.Contain(">eos.abc1</string>"));
}
