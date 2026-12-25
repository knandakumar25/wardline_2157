using Godot;

namespace Wardline;

/// <summary>Volume and language controls of the settings popup. Display labels map to catalog names.</summary>
public partial class AudioOptions : Control
{
    /// <summary>Display name to locale, from the shared language catalog.</summary>
    public Godot.Collections.Dictionary Languages { get; private set; } = new();

    /// <summary>The display name picked, or "".</summary>
    public string SelectedLanguage { get; set; } = "";

    /// <summary>The volume slider, or null.</summary>
    private HSlider Slider => GetNodeOrNull<HSlider>("VBoxContainer/MasterSlider");

    /// <summary>Shows the current volume and language, and follows later language changes.</summary>
    public override void _Ready()
    {
        HSlider slider = Slider;
        if (slider != null)
        {
            slider.Value = Mathf.DbToLinear(AudioServer.GetBusVolumeDb(0));
            UpdateVolumeLabel(slider.Value);
            slider.ValueChanged += UpdateVolumeLabel;
        }
        Languages = LocaleService.GetLanguages();
        // The saved language can arrive after this screen is built.
        if (LocaleService.Instance != null)
            LocaleService.Instance.LanguageChanged += ShowLanguage;
        ShowLanguage("");
    }

    /// <summary>Stops following language changes.</summary>
    public override void _ExitTree()
    {
        if (LocaleService.Instance != null)
            LocaleService.Instance.LanguageChanged -= ShowLanguage;
    }

    /// <summary>Selects the entry for the language in use.</summary>
    private void ShowLanguage(string catalogName)
    {
        string current = LocaleService.Canonical(TranslationServer.GetLocale());
        foreach (var (name, locale) in Languages)
        {
            if (locale.AsString() != current)
                continue;
            SelectedLanguage = name.AsString();
            var button = GetNodeOrNull<Button>("VBoxContainer/LanguageButton");
            if (button != null)
                button.Text = SelectedLanguage;
            break;
        }
    }

    /// <summary>The localized volume with its percentage.</summary>
    private void UpdateVolumeLabel(double value)
    {
        var label = GetNodeOrNull<Label>("VBoxContainer/VolumeLabel");
        if (label != null)
            label.Text = $"{Tr("Volume")}   [ {Mathf.RoundToInt(value * 100.0)}% ]";
    }

    /// <summary>Applies the picked language in place, without reloading missions or restarting audio.</summary>
    public void ApplyLanguageChange()
    {
        if (SelectedLanguage.Length == 0 || !Languages.TryGetValue(SelectedLanguage, out Variant locale))
            return;
        LocaleService.Instance?.ApplyLocale(locale.AsString());
        if (Slider is HSlider slider)
            UpdateVolumeLabel(slider.Value);
    }
}
