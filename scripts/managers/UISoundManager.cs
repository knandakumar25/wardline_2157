using System;
using Godot;

namespace Wardline;

/// <summary>
/// Autoload: synthesises three short UI blips at start-up and plays them through a circular pool of
/// players, so rapid hovers overlap instead of cutting each other off.
/// </summary>
public partial class UISoundManager : Node
{
    private const int PoolSize = 8;
    private const int SampleRate = 44100;

    /// <summary>The running autoload.</summary>
    public static UISoundManager Instance { get; private set; }

    private readonly AudioStreamPlayer[] _pool = new AudioStreamPlayer[PoolSize];
    private int _next;
    private AudioStreamWav _hover, _click, _transition;

    /// <summary>Enforces the singleton, builds the pool and synthesises the sounds.</summary>
    public override void _Ready()
    {
        if (Instance != null && Instance != this)
        {
            QueueFree();
            return;
        }
        Instance = this;
        for (int i = 0; i < PoolSize; i++)
        {
            _pool[i] = new AudioStreamPlayer { Name = $"UIAudioPlayer_{i}", Bus = "Master", VolumeDb = 2.0f };
            AddChild(_pool[i]);
        }
        _hover = SynthTone(1200.0, 1600.0, 0.04, 0.4);
        _click = SynthTone(400.0, 900.0, 0.06, 0.7);
        _transition = SynthTone(700.0, 250.0, 0.14, 0.5);
    }

    /// <summary>Clears the singleton.</summary>
    public override void _ExitTree()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>A 16-bit mono sweep under a sine envelope, which stops clicks at both ends.</summary>
    private static AudioStreamWav SynthTone(double startFreq, double endFreq, double seconds, double volume)
    {
        int total = (int)(SampleRate * seconds);
        var buffer = new byte[total * 2];
        double phase = 0.0;
        for (int i = 0; i < total; i++)
        {
            double t = (double)i / total;
            phase += Math.Tau * (startFreq + (endFreq - startFreq) * t) / SampleRate;
            double value = Math.Sin(phase) * Math.Sin(t * Math.PI) * volume;
            short sample = (short)Math.Clamp((int)(value * 32767.0), short.MinValue, short.MaxValue);
            System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(i * 2), sample);
        }
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = SampleRate, Stereo = false,
            LoopMode = AudioStreamWav.LoopModeEnum.Disabled, Data = buffer,
        };
    }

    /// <summary>Plays the hover blip.</summary>
    public void PlayHoverSound() => Play(_hover);

    /// <summary>Plays the click sound.</summary>
    public void PlayClickSound() => Play(_click);

    /// <summary>Plays the scene-transition slide.</summary>
    public void PlayTransitionSound() => Play(_transition);

    /// <summary>Gives the stream to the next player in the pool.</summary>
    private void Play(AudioStreamWav stream)
    {
        if (stream == null || _pool[_next] == null)
            return;
        AudioStreamPlayer player = _pool[_next];
        _next = (_next + 1) % PoolSize;
        player.Stream = stream;
        player.Play();
    }

    /// <summary>Connects every button under <paramref name="root"/> to the sounds, once each.</summary>
    public static void AutoWireButtons(Node root)
    {
        if (root == null || Instance == null)
            return;
        foreach (Node child in root.GetChildren())
        {
            if (child is Button button && !button.HasMeta("ui_sound_wired"))
            {
                button.SetMeta("ui_sound_wired", true);
                // A CyberButton plays its own hover sound.
                if (!IsCyberButton(button))
                    button.FocusEntered += () => Instance?.PlayHoverSound();
                button.Pressed += () => Instance?.PlayClickSound();
            }
            AutoWireButtons(child);
        }
    }

    /// <summary>True when the button's script is the CyberButton class.</summary>
    private static bool IsCyberButton(Button button)
    {
        var script = button.GetScript().As<Script>();
        return script != null && script.ResourcePath.GetFile().ToLowerInvariant().Replace("_", "").StartsWith("cyberbutton", StringComparison.Ordinal);
    }
}
