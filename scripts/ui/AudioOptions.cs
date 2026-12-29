using Godot;

namespace Wardline;

/// <summary>Volume control of the settings popup.</summary>
public partial class AudioOptions : Control
{
    /// <summary>The volume slider, or null.</summary>
    private HSlider Slider => GetNodeOrNull<HSlider>("VBoxContainer/MasterSlider");

    /// <summary>Shows the current volume.</summary>
    public override void _Ready()
    {
        HSlider slider = Slider;
        if (slider != null)
        {
            slider.Value = Mathf.DbToLinear(AudioServer.GetBusVolumeDb(0));
            UpdateVolumeLabel(slider.Value);
            slider.ValueChanged += UpdateVolumeLabel;
        }
    }

    /// <summary>The volume with its percentage.</summary>
    private void UpdateVolumeLabel(double value)
    {
        var label = GetNodeOrNull<Label>("VBoxContainer/VolumeLabel");
        if (label != null)
            label.Text = $"{Tr("Volume")}   [ {Mathf.RoundToInt(value * 100.0)}% ]";
    }
}
