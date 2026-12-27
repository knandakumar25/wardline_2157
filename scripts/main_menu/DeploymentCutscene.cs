using Godot;

namespace Wardline;

/// <summary>
/// Forty-second live deployment cinematic with the narration as its timeline. Missing, ended or stalled
/// narration falls back to elapsed time.
/// </summary>
public partial class DeploymentCutscene : Control
{
    /// <summary>Raised once, when the cinematic ends or is skipped.</summary>
    [Signal] public delegate void CompletedEventHandler();

    private const string Briefing = "res://scenes/main_menu/story_intro.tscn";
    private const string Voice = "res://assets/cutscenes/deployment/narration.ogg";
    private const double Duration = 40.0;

    private static readonly (double From, double To, string Line)[] Cues =
    {
        (1.0, 9.5, "Beyond the neon, the city waits. Every rooftop is watched. Every signal is traced."),
        (11.0, 19.5, "But one operative moves beyond their reach. Cyber Shogun. Your deployment begins tonight."),
        (21.0, 31.0, "Follow the rooftops. Keep your blade ready. Somewhere beneath these lights, the resistance is still alive."),
        (33.0, 39.0, "This is AXIOM-7. Secure channel established. Stand by for your mission briefing."),
    };

    private static readonly string[] Shots =
        { "01  /  OCCUPIED CITY", "02  /  CYBER SHOGUN", "03  /  DEPLOYMENT", "04  /  SECURE TRANSMISSION" };

    /// <summary>QA may disable the scene change.</summary>
    [Export] public bool TransitionToBriefing { get; set; } = true;

    /// <summary>The narration file; "" plays silently.</summary>
    [Export] public string NarrationPath { get; set; } = Voice;

    /// <summary>True once finishing has started.</summary>
    public bool Transitioning { get; private set; }

    /// <summary>Seconds shown.</summary>
    public double Elapsed { get; private set; }

    private double _lastAudio = -1.0, _stalled;
    private string _previousContext = "menu";
    private Godot.Collections.Array<string> _previousActions = new();
    private AudioStreamPlayer _narrator;
    private Label _subtitle, _shotLabel;
    private DeploymentStage _stage;
    private DeploymentStage3D _picture;
    private ColorRect _fade;
    private Button _skip;

    /// <summary>Stops menu music, sets up skipping and starts the narration.</summary>
    public override void _Ready()
    {
        _narrator = GetNode<AudioStreamPlayer>("Narrator");
        _subtitle = GetNode<Label>("UI/SubtitlePanel/Subtitle");
        _stage = GetNode<DeploymentStage>("Frame/Screen/World/Stage");
        _fade = GetNode<ColorRect>("UI/Fade");
        _shotLabel = GetNode<Label>("UI/ShotLabel");
        _skip = GetNode<Button>("UI/Skip");
        Global.Instance?.StopMenuMusic();
        Global.Instance?.SetControlPromptVisible(false);
        _skip.Pressed += Finish;
        _skip.GrabFocus();
        if (InputPromptService.Instance is { } prompts)
        {
            _previousContext = prompts.Context;
            _previousActions = prompts.ContextActions;
            prompts.SetContext("cinematic", new Godot.Collections.Array<string> { "deployment_skip" });
            prompts.PromptsChanged += RefreshSkipPrompt;
        }
        _skip.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        RefreshSkipPrompt();
        // Skip to the briefing when the cutscene art is missing.
        if (!DeploymentStage.ArtAvailable())
        {
            Callable.From(Finish).CallDeferred();
            return;
        }
        // The 3D picture replaces the painted one, which stops rendering.
        GetNode<SubViewportContainer>("Frame/Screen").Visible = false;
        GetNode<SubViewport>("Frame/Screen/World").RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        _picture = new DeploymentStage3D();
        GetNode<Control>("Frame").AddChild(_picture);
        if (NarrationPath.Length > 0 && ResourceLoader.Exists(NarrationPath))
        {
            _narrator.Stream = GD.Load<AudioStream>(NarrationPath);
            ApplyVoiceGain(NarrationPath);
            _narrator.Play();
        }
        SeekVisuals(0.0);
    }

    /// <summary>Shows the current skip binding on the button.</summary>
    private void RefreshSkipPrompt()
    {
        if (IsInstanceValid(_skip))
            InputPromptService.Instance?.SetActionButton(_skip, Tr("Skip"), "deployment_skip");
    }

    /// <summary>
    /// Level-matches the narration with the briefing that follows. Boosts apply only with the limited
    /// Voice bus, and not on Web, whose sample playback skips bus effects.
    /// </summary>
    private void ApplyVoiceGain(string path)
    {
        float gain = VoiceGain.GainDb(path);
        if (AudioServer.GetBusIndex(VoiceGain.VoiceBus) >= 0)
            _narrator.Bus = VoiceGain.VoiceBus;
        if (gain > 0.0f && OS.HasFeature("web"))
            gain = 0.0f;
        _narrator.VolumeDb += gain;
    }

    /// <summary>Follows the audio clock, compensating latency and recovering from stalls.</summary>
    public override void _Process(double delta)
    {
        if (Transitioning)
            return;
        double clock = Elapsed + delta;
        if (IsInstanceValid(_narrator) && _narrator.Playing)
        {
            double position = _narrator.GetPlaybackPosition();
            double audio = Mathf.Max(0.0, position + AudioServer.GetTimeSinceLastMix() - AudioServer.GetOutputLatency());
            _stalled = position <= _lastAudio ? _stalled + delta : 0.0;
            _lastAudio = position;
            if (_stalled < 0.5)
                clock = Mathf.Max(Elapsed, audio);
        }
        SeekVisuals(clock);
        if (Elapsed >= Duration)
            Finish();
    }

    /// <summary>Seeks shots and subtitles; never seeks the narration.</summary>
    public void SeekVisuals(double time)
    {
        Elapsed = Mathf.Clamp(time, 0.0, Duration);
        if (!IsInsideTree() || !IsInstanceValid(_stage))
            return;
        _stage.Sample(Elapsed);
        _picture?.Sample(Elapsed);
        _subtitle.Text = SubtitleAt(Elapsed);
        GetNode<Control>("UI/SubtitlePanel").Visible = _subtitle.Text.Length > 0;
        _shotLabel.Text = Shots[Elapsed < 10 ? 0 : Elapsed < 20 ? 1 : Elapsed < 32 ? 2 : 3];
        // Only the opening and final handoff fade; shot cuts stay continuous.
        Color fade = _fade.Color;
        fade.A = Mathf.Max(1.0f - Mathf.SmoothStep(0.0f, 0.8f, (float)Elapsed), Mathf.SmoothStep(39.0f, 40.0f, (float)Elapsed));
        _fade.Color = fade;
        var scan = (ShaderMaterial)GetNode<CanvasItem>("Frame/Screen/World/Stage/Transmission/AXIOM7").Material;
        scan.SetShaderParameter("seconds", Elapsed);
    }

    /// <summary>The localized line of the cue at a time, or "".</summary>
    public string SubtitleAt(double time)
    {
        foreach (var (from, to, line) in Cues)
        {
            if (time >= from && time < to)
                return Tr(line);
        }
        return "";
    }

    /// <summary>Catches a click or touch on Skip before another owner does.</summary>
    public override void _Input(InputEvent input)
    {
        InputPromptService.Instance?.ObserveInput(input);
        if (Transitioning || !IsInsideTree())
            return;
        Vector2 point;
        if (input is InputEventScreenTouch { Pressed: true } touch)
            point = touch.Position;
        else if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse)
            point = mouse.Position;
        else
            return;
        if (!_skip.GetGlobalRect().HasPoint(point))
            return;
        GetViewport().SetInputAsHandled();
        Finish();
    }

    /// <summary>Keyboard and controller skip.</summary>
    public override void _UnhandledInput(InputEvent input)
    {
        if (!IsInsideTree())
            return;
        if (input.IsActionPressed("ui_cancel") || input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start })
        {
            GetViewport().SetInputAsHandled();
            Finish();
        }
    }

    /// <summary>Stops once and defers the scene change.</summary>
    public void Finish()
    {
        if (Transitioning || !IsInsideTree())
            return;
        Transitioning = true;
        SetProcess(false);
        StopAudio();
        EmitSignal(SignalName.Completed);
        if (TransitionToBriefing)
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, Briefing);
    }

    /// <summary>Stops the narration.</summary>
    private void StopAudio()
    {
        if (IsInstanceValid(_narrator))
            _narrator.Stop();
    }

    /// <summary>Stops audio and restores the prompt context.</summary>
    public override void _ExitTree()
    {
        StopAudio();
        SetProcess(false);
        if (InputPromptService.Instance is { } prompts)
        {
            prompts.PromptsChanged -= RefreshSkipPrompt;
            if (prompts.Context == "cinematic" && prompts.ContextActions.Contains("deployment_skip"))
                prompts.SetContext(_previousContext, _previousActions);
        }
        Global.Instance?.SetControlPromptVisible(true);
    }
}
