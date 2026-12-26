namespace Wardline;

/// <summary>Shared enums and the binding token of the input prompt system.</summary>
public static class PromptTypes
{
    /// <summary>What kind of physical input a binding is.</summary>
    public enum InputKind { Keyboard, MouseButton, ControllerButton, ControllerAxis }

    /// <summary>The text-label family of a controller.</summary>
    public enum ControllerFamily { Unknown, Xbox, PlayStation }

    /// <summary>The controller button-image sets. None means no images, so text labels are kept.</summary>
    public enum GlyphSet { None, Xbox360, XboxOne, XboxSeries, Ps5 }

    /// <summary>
    /// Prompt glyph style. The numbers are saved in input_prompt_settings.glyph_style, so existing
    /// values never change and new ones are appended. 3 was the Nintendo
    /// Switch style, removed on 2026-12-26; do not reuse it.
    /// </summary>
    public enum GlyphStyle { AutoDetect = 0, Xbox = 1, PlayStation = 2, Keyboard = 4, Xbox360 = 5, XboxOne = 6 }

    /// <summary>
    /// A binding's physical identity, localized text and, for controller bindings when an image set is
    /// active, the button image path ("" means draw the label). Equality is by every field.
    /// </summary>
    public sealed record BindingToken(InputKind Kind, int PhysicalCode, float AxisDirection, bool Shift, bool Ctrl,
        bool Alt, bool Meta, string Label, string GlyphPath = "");
}
