using System;
using System.Text;
using Godot;

namespace Wardline;

/// <summary>
/// Carries controller button images through ordinary prompt strings and draws them in rich labels.
/// <see cref="Mark"/> wraps an image path and its text label in three private-use characters. A marked
/// string must reach a label only through <see cref="SetLabel"/> or <see cref="ToPlain"/>.
/// </summary>
public static class InputGlyphText
{
    private const char Open = '\uE000';
    private const char Split = '\uE001';
    private const char Close = '\uE002';

    /// <summary>Meta key holding the plain text of a rich prompt label.</summary>
    public const string PlainMeta = "input_prompt_plain";

    /// <summary>Builds one image marker; <paramref name="label"/> is shown when images are not drawn.</summary>
    public static string Mark(string path, string label) => $"{Open}{path}{Split}{label}{Close}";

    /// <summary>True when the text holds at least one image marker.</summary>
    public static bool HasImage(string text) => text.Contains(Open);

    /// <summary>Replaces every marker with its text label.</summary>
    public static string ToPlain(string text) => Convert(text, 0, false);

    /// <summary>
    /// Converts marked text to BBCode: markers become images <paramref name="height"/> pixels tall and
    /// brackets are escaped, so translated text is never read as a tag.
    /// </summary>
    public static string ToBbcode(string text, int height) => Convert(text, height, true);

    /// <summary>Walks the string once, expanding markers to images or labels.</summary>
    private static string Convert(string text, int height, bool rich)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        var output = new StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            int split = c == Open ? text.IndexOf(Split, i + 1) : -1;
            int close = split > 0 ? text.IndexOf(Close, split + 1) : -1;
            if (close > 0)
            {
                string path = text.Substring(i + 1, split - i - 1);
                string label = text.Substring(split + 1, close - split - 1);
                output.Append(rich ? $"[img height={height}]{path}[/img]" : label);
                i = close;
                continue;
            }
            // A stray marker character is dropped rather than shown.
            if (c is Open or Split or Close)
                continue;
            if (rich && c == '[')
                output.Append("[lb]");
            else if (rich && c == ']')
                output.Append("[rb]");
            else
                output.Append(c);
        }
        return output.ToString();
    }

    /// <summary>Creates a prompt label that can show button images.</summary>
    public static RichTextLabel CreateLabel(int fontSize, Color color, Font font = null)
    {
        var label = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
            // The 128 px images are shrunk to text height; mipmaps keep them smooth.
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
        };
        label.AddThemeFontSizeOverride("normal_font_size", fontSize);
        label.AddThemeColorOverride("default_color", color);
        if (font != null)
            label.AddThemeFontOverride("normal_font", font);
        return label;
    }

    /// <summary>Shows marked text in a rich label and keeps the plain version in its meta.</summary>
    public static void SetLabel(RichTextLabel label, string text)
    {
        if (!GodotObject.IsInstanceValid(label))
            return;
        int height = Mathf.RoundToInt(Math.Max(12.0f, label.GetThemeFontSize("normal_font_size")) * 1.35f);
        label.SetMeta(PlainMeta, ToPlain(text));
        label.Text = ToBbcode(text, height);
    }

    /// <summary>What a prompt control says, without images.</summary>
    public static string Plain(Control control) => control switch
    {
        RichTextLabel rich => rich.HasMeta(PlainMeta) ? rich.GetMeta(PlainMeta).AsString() : rich.GetParsedText(),
        Label label => label.Text,
        Button button => button.HasMeta(PlainMeta) && button.Text.Length == 0 ? button.GetMeta(PlainMeta).AsString() : button.Text,
        _ => "",
    };

    /// <summary>
    /// Replaces a scene-authored label with an equivalent rich label in the same place. The old label is
    /// freed, so callers must keep the returned node.
    /// </summary>
    public static RichTextLabel Upgrade(Label label)
    {
        RichTextLabel rich = CreateLabel(label.GetThemeFontSize("font_size"), label.GetThemeColor("font_color"), label.GetThemeFont("font"));
        rich.Name = label.Name;
        rich.Visible = label.Visible;
        rich.Modulate = label.Modulate;
        rich.SelfModulate = label.SelfModulate;
        rich.ZIndex = label.ZIndex;
        rich.HorizontalAlignment = label.HorizontalAlignment;
        rich.VerticalAlignment = label.VerticalAlignment;
        rich.AutowrapMode = label.AutowrapMode == TextServer.AutowrapMode.Off ? TextServer.AutowrapMode.Off : TextServer.AutowrapMode.WordSmart;
        rich.SizeFlagsHorizontal = label.SizeFlagsHorizontal;
        rich.SizeFlagsVertical = label.SizeFlagsVertical;
        rich.SizeFlagsStretchRatio = label.SizeFlagsStretchRatio;
        rich.CustomMinimumSize = label.CustomMinimumSize;
        rich.AnchorLeft = label.AnchorLeft;
        rich.AnchorTop = label.AnchorTop;
        rich.AnchorRight = label.AnchorRight;
        rich.AnchorBottom = label.AnchorBottom;
        rich.OffsetLeft = label.OffsetLeft;
        rich.OffsetTop = label.OffsetTop;
        rich.OffsetRight = label.OffsetRight;
        rich.OffsetBottom = label.OffsetBottom;
        rich.GrowHorizontal = label.GrowHorizontal;
        rich.GrowVertical = label.GrowVertical;
        if (label.HasThemeColorOverride("font_outline_color"))
            rich.AddThemeColorOverride("font_outline_color", label.GetThemeColor("font_outline_color"));
        if (label.HasThemeConstantOverride("outline_size"))
            rich.AddThemeConstantOverride("outline_size", label.GetThemeConstant("outline_size"));
        if (label.HasThemeColorOverride("font_shadow_color"))
            rich.AddThemeColorOverride("font_shadow_color", label.GetThemeColor("font_shadow_color"));
        SetLabel(rich, label.Text);
        Node parent = label.GetParent();
        if (parent != null)
        {
            int index = label.GetIndex();
            parent.RemoveChild(label);
            parent.AddChild(rich);
            parent.MoveChild(rich, index);
        }
        label.QueueFree();
        return rich;
    }

    /// <summary>
    /// Shows marked text on a button. Buttons cannot draw BBCode, so text with an image is drawn by a
    /// mouse-transparent rich label child and the button's own text is cleared.
    /// </summary>
    public static void SetButton(Button button, string text)
    {
        if (!GodotObject.IsInstanceValid(button))
            return;
        var overlay = button.GetNodeOrNull<RichTextLabel>("PromptGlyphs");
        if (!HasImage(text))
        {
            if (overlay != null)
                overlay.Visible = false;
            button.Text = text;
            // The tooltip and saved plain text only exist for the image overlay.
            if (button.HasMeta(PlainMeta))
            {
                button.RemoveMeta(PlainMeta);
                button.TooltipText = "";
            }
            return;
        }
        if (overlay == null)
        {
            overlay = CreateLabel(button.GetThemeFontSize("font_size"), button.GetThemeColor("font_color"), button.GetThemeFont("font"));
            overlay.Name = "PromptGlyphs";
            overlay.FitContent = false;
            overlay.HorizontalAlignment = HorizontalAlignment.Center;
            overlay.VerticalAlignment = VerticalAlignment.Center;
            overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            overlay.OffsetLeft = 8;
            overlay.OffsetRight = -8;
            button.AddChild(overlay);
        }
        // With its text cleared, a button in a container would shrink to nothing. Keep the width the
        // plain text needed.
        string plain = ToPlain(text);
        float width = button.GetThemeFont("font").GetStringSize(plain, HorizontalAlignment.Left, -1, button.GetThemeFontSize("font_size")).X + 24.0f;
        button.CustomMinimumSize = new Vector2(Math.Max(button.CustomMinimumSize.X, width), button.CustomMinimumSize.Y);
        button.Text = "";
        overlay.Visible = true;
        SetLabel(overlay, text);
        button.SetMeta(PlainMeta, plain);
        button.TooltipText = plain;
    }
}
