using Godot;

namespace Wardline;

/// <summary>
/// The campaign credits card shown once after the Mission 12 results (since the 2026-12-13 Wardline soundtrack).
/// It lists who made the game, plays the 45-second <c>credits</c> score cue once on the Music bus, and returns to the
/// main menu when the cue ends or the player skips with the <c>cinematic_skip</c> action or the Skip button.
/// If the cue file is missing, the card stays for <see cref="SilentSeconds"/> so the names can still be read.
/// </summary>
public partial class CampaignCredits : Control
{
	/// <summary>Scene this screen is loaded from; the final results screen opens it.</summary>
	public const string ScenePath = "res://scenes/ui/campaign_credits.tscn";

	/// <summary>Scene the player returns to when the credits end.</summary>
	public const string MainMenuScene = "res://scenes/main_menu/main_menu.tscn";

	/// <summary>Resource path of the credits score cue.</summary>
	public const string CuePath = "res://assets/music/wardline/credits.ogg";

	/// <summary>How long the card stays up when the score file is missing, in seconds.</summary>
	public const double SilentSeconds = 45;

	/// <summary>Role and name pairs. Roles are translation keys (all 17 locales are in the translation sheet); names are shown as written.</summary>
	public static readonly (string Role, string Name)[] Attributions =
	{
		("Game development", "Karthik Nandakumar"),
		("Pixel art tools", "SpriteCook"),
		("Voice synthesis", "ElevenLabs"),
		("Soundtrack generation", "ACE-Step"),
		("Controller prompt artwork", "Kenney · Input Prompts 1.5A"),
	};

	private AudioStreamPlayer? _music;
	private double _silentLeft = -1;
	private bool _finished;

	/// <summary>Builds the card, starts the score cue and prepares the skip input.</summary>
	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		GetTree().Paused = false;
		// A mission or the menu may still be playing its own score; the credits cue replaces it.
		Global.Instance?.StopMenuMusic();
		SetAnchorsPreset(LayoutPreset.FullRect);
		BuildLayout();
		StartCue();
	}

	/// <summary>Draws the dark background, the title, one role/name pair per attribution and the Skip button.</summary>
	private void BuildLayout()
	{
		var background = new ColorRect { Color = new Color(.025f, .045f, .075f), MouseFilter = MouseFilterEnum.Stop };
		background.SetAnchorsPreset(LayoutPreset.FullRect);
		AddChild(background);
		Cutscene3D.Backdrop(this, background);

		var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		column.SetAnchorsPreset(LayoutPreset.FullRect);
		column.AddThemeConstantOverride("separation", 10);
		AddChild(column);

		column.AddChild(Line("Wardline 2157", 66, new Color(.86f, .96f, 1f)));
		column.AddChild(Line(Tr("Credits"), 36, new Color(0f, .9f, 1f)));
		column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 24) });
		foreach (var (role, name) in Attributions)
		{
			column.AddChild(Line(Tr(role), 23, new Color(0f, .9f, 1f)));
			column.AddChild(Line(name, 31, new Color(.86f, .96f, 1f)));
			column.AddChild(new Control { CustomMinimumSize = new Vector2(0, 14) });
		}

		var skip = new Button { Text = Tr("Skip"), CustomMinimumSize = new Vector2(450, 60), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
		skip.AddThemeFontSizeOverride("font_size", 25);
		skip.Pressed += Finish;
		column.AddChild(skip);
		skip.GrabFocus();
	}

	/// <summary>Creates one centred label.</summary>
	/// <param name="text">Text to show.</param>
	/// <param name="size">Font size in pixels.</param>
	/// <param name="tint">Font colour.</param>
	private static Label Line(string text, int size, Color tint)
	{
		var label = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", tint);
		return label;
	}

	/// <summary>Plays the credits cue once on the Music bus at its measured gain, or starts the silent timer when the file is missing.</summary>
	private void StartCue()
	{
		var stream = ResourceLoader.Exists(CuePath) ? GD.Load<AudioStream>(CuePath) : null;
		if (stream == null) { _silentLeft = SilentSeconds; return; }
		_music = new AudioStreamPlayer { Stream = stream, Bus = MusicGain.Bus, VolumeDb = MusicGain.GainDb(CuePath) };
		_music.Finished += Finish;
		AddChild(_music);
		_music.Play();
	}

	/// <summary>Counts down the silent card's reading time.</summary>
	/// <param name="delta">Seconds since the last frame.</param>
	public override void _Process(double delta)
	{
		if (_finished || _silentLeft < 0) return;
		_silentLeft -= delta;
		if (_silentLeft <= 0) Finish();
	}

	/// <summary>Skips the credits with the shared cinematic skip input (keyboard or controller).</summary>
	/// <param name="event">The input event.</param>
	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event.IsActionPressed("cinematic_skip")) { GetViewport().SetInputAsHandled(); Finish(); }
	}

	/// <summary>Stops the cue and returns to the main menu, once.</summary>
	private void Finish()
	{
		if (_finished) return;
		_finished = true;
		_music?.Stop();
		Callable.From(() => GetTree().ChangeSceneToFile(MainMenuScene)).CallDeferred();
	}
}
