using Godot;

namespace Wardline;

/// <summary>Localized world labels use stable English-source aliases.</summary>
public static class WorldText
{
    /// <summary>Resolves an English source phrase through the translation server.</summary>
    public static string GetText(string source) => TranslationServer.Translate(source);
}
