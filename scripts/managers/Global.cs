using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;

namespace Wardline;

/// <summary>
/// Global game state (autoload): progress across scenes, display and language settings, fonts, the
/// control prompt bar and the menu score player.
/// </summary>
public partial class Global : Node
{
    /// <summary>Raised when the prompts change: device, bindings, controller family, context or language.</summary>
    [Signal] public delegate void InputDeviceChangedEventHandler(bool isGamepad);

    private const string TranslationsDir = "res://assets/translations/";
    private const string Orbitron = "res://assets/fonts/Orbitron-VariableFont.ttf";
    private const string ThemePath = "res://assets/themes/cyber_shogun.tres";

    /// <summary>The autoload.</summary>
    public static Global Instance { get; private set; }

    /// <summary>Set when the player reaches a mission's finish.</summary>
    public bool ReachedFinish { get; set; }

    /// <summary>The active operative.</summary>
    public string SelectedCharacter { get; set; } = "Cyber Shogun";

    /// <summary>Highest mission reached; set from the save on Continue and raised by <see cref="UnlockNextLevel"/>.</summary>
    public int UnlockedLevels { get; set; } = 1;

    /// <summary>"Windowed Fullscreen", "Windowed" or "Fullscreen".</summary>
    public string CurrentDisplayMode { get; set; } = "Windowed Fullscreen";

    /// <summary>The language the game was started in: the operating system's, or --language.</summary>
    public string SystemLocale { get; private set; } = "en";

    /// <summary>The menu and exploration score player, made on first use.</summary>
    public AudioStreamPlayer MenuMusicPlayer { get; private set; }

    /// <summary>Whether prompts show controller buttons.</summary>
    public bool IsGamepadMode { get; private set; }

    /// <summary>The prompt bar's text control (a RichTextLabel; tests may substitute a Label).</summary>
    public Control PromptLabel { get; set; }

    /// <summary>Score players whose level the duck table adjusts, with their own base gain in dB.</summary>
    private readonly Dictionary<AudioStreamPlayer, float> _scorePlayers = new();

    /// <summary>Active ducks by source (for example pause, voice, fanfare) in dB; they add together.</summary>
    private readonly Dictionary<string, float> _scoreDucks = new();

    /// <summary>True when there is no window (tests, tools).</summary>
    private static bool Headless => DisplayServer.GetName() == "headless";

    /// <inheritdoc/>
    public override void _EnterTree() => Instance = this;

    /// <summary>Applies the display, translations, language and fonts, and watches gamepads.</summary>
    public override void _Ready()
    {
        // Read before anything changes it: at start-up this is the OS language (or --language).
        SystemLocale = TranslationServer.GetLocale();
        // Global is registered before SessionManager, so wait until every autoload exists.
        Callable.From(ConnectAccountSettings).CallDeferred();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (!Headless)
        {
            ApplyDisplayMode(CurrentDisplayMode);
            // Keep the device awake during play.
            DisplayServer.ScreenSetKeepOn(true);
        }
        RegisterAllTranslations();
        // A language picked in Settings replaces this once the local save has loaded.
        TranslationServer.SetLocale(LocaleCatalog.Resolve(SystemLocale).Iso);
        GD.Print($"Global: Locale set to '{TranslationServer.GetLocale()}' (system: '{SystemLocale}')");
        UpdateFontForLocale(TranslationServer.GetLocale());
        Input.Singleton.JoyConnectionChanged += OnJoyConnectionChanged;
        InputPromptService.Instance.PromptsChanged += OnPromptsChanged;
        SetupPromptBanner();
    }

    /// <summary>Registers every translation file, also under its ISO code.</summary>
    private void RegisterAllTranslations()
    {
        using DirAccess dir = DirAccess.Open(TranslationsDir);
        if (dir == null)
            return;
        foreach (string file in dir.GetFiles().Where(name => name.EndsWith(".translation")))
        {
            string path = TranslationsDir + file;
            if (!ResourceLoader.Exists(path) || GD.Load(path) is not Translation translation)
                continue;
            LocaleService.RegisterSourceAliases(translation);
            TranslationServer.AddTranslation(translation);
            string iso = LocaleService.Iso(translation.Locale);
            if (iso != translation.Locale)
            {
                var copy = (Translation)translation.Duplicate();
                copy.Locale = iso;
                TranslationServer.AddTranslation(copy);
            }
        }
    }

    /// <summary>
    /// Builds the telemetry bar at the top of the screen that shows the active control scheme.
    /// </summary>
    private void SetupPromptBanner()
    {
        if (Headless)
            return;
        var canvas = new CanvasLayer { Layer = 90 };
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        canvas.AddChild(root);

        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
        margin.AddThemeConstantOverride("margin_top", 10);
        margin.AddThemeConstantOverride("margin_left", 28);
        margin.AddThemeConstantOverride("margin_right", 28);
        root.AddChild(margin);

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        margin.AddChild(row);
        var panel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        panel.AddThemeStyleboxOverride("panel", BannerStyle());
        var inner = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        inner.AddThemeConstantOverride("separation", 14);
        panel.AddChild(inner);

        var font = GD.Load<Font>(Orbitron);
        var tag = new Label { Text = "◆ AXIOM-OS v4.7" };
        if (font != null)
            tag.AddThemeFontOverride("font", font);
        tag.AddThemeFontSizeOverride("font_size", 12);
        tag.AddThemeColorOverride("font_color", new Color(1.0f, 0.15f, 0.58f, 0.92f));
        inner.AddChild(tag);

        // Button images are 128 px shrunk to text height; mipmaps keep them smooth.
        var rich = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        if (font != null)
            rich.AddThemeFontOverride("normal_font", font);
        rich.AddThemeFontSizeOverride("normal_font_size", 13);
        rich.AddThemeColorOverride("default_color", new Color(0.0f, 0.95f, 1.0f, 0.95f));
        PromptLabel = rich;
        inner.AddChild(rich);

        row.AddChild(panel);
        AddChild(canvas);
        UpdatePromptText();
    }

    /// <summary>The GoHUD cut-corner style of the prompt bar (the add-on stays GDScript).</summary>
    private static StyleBox BannerStyle()
    {
        var script = GD.Load<GDScript>("res://addons/gohud/widgets/go_stylebox_cut.gd");
        var style = (StyleBox)script.New().AsGodotObject();
        style.Set("bg_color", new Color(0.02f, 0.055f, 0.12f, 0.88f));
        style.Set("border_color", new Color(0.0f, 0.78f, 0.96f, 0.72f));
        style.Set("border_width", 1.5f);
        style.Set("cut", 10.0f);
        style.Set("cut_corners", script.GetScriptConstantMap()["DIAGONAL"]);
        style.Set("edge_color", new Color(0.0f, 0.95f, 1.0f, 0.95f));
        style.Set("edge_width", 2.5f);
        style.Set("edge_side", (int)Side.Top);
        style.Set("glow_color", new Color(0.0f, 0.88f, 1.0f, 0.22f));
        style.Set("glow_size", 5.0f);
        style.ContentMarginTop = 7.0f;
        style.ContentMarginBottom = 7.0f;
        style.ContentMarginLeft = 18.0f;
        style.ContentMarginRight = 18.0f;
        return style;
    }

    /// <summary>Updates the prompt bar for the active input device.</summary>
    public void UpdatePromptText()
    {
        if (!IsInstanceValid(PromptLabel))
            return;
        // Controller button images, 18 px tall to sit with the 13 px text.
        if (PromptLabel is RichTextLabel rich)
            rich.Text = InputPromptService.Instance.GetRichContextText(18);
        else if (PromptLabel is Label label)
            label.Text = InputPromptService.Instance.GetContextText();
    }

    /// <summary>Refreshes the bar and tells listeners.</summary>
    private void OnPromptsChanged()
    {
        IsGamepadMode = InputPromptService.Instance.IsGamepad;
        UpdatePromptText();
        EmitSignal(SignalName.InputDeviceChanged, IsGamepadMode);
    }

    /// <summary>Shows a toast when a gamepad is connected or removed.</summary>
    private void OnJoyConnectionChanged(long device, bool connected) =>
        ShowGamepadToast(connected
            ? NintendoControllerBlock.IsNintendo(Input.GetJoyName((int)device), 0)
                || Input.GetJoyInfo((int)device).TryGetValue("vendor_id", out Variant vendor)
                    && ControllerGlyphCatalog.ParseId(vendor.ToString()) == NintendoControllerBlock.Vendor
                ? "\u26a0\ufe0f NINTENDO CONTROLLERS ARE NOT SUPPORTED"
                : "\U0001F3AE GAMEPAD CONNECTED: " + Input.GetJoyName((int)device)
            : "\u26a0\ufe0f GAMEPAD DISCONNECTED");

    /// <summary>"Navigate, Select, Back" with the current bindings.</summary>
    public string GetNavPrompt()
    {
        var prompts = InputPromptService.Instance;
        return $"{Tr("Navigate")}: [ {prompts.Binding("ui_up")} / {prompts.Binding("ui_down")} ]   |   "
            + $"{Tr("Select")}: [ {prompts.Binding("ui_accept")} ]   |   {Tr("Back")}: [ {prompts.Binding("ui_cancel")} ]";
    }

    /// <summary>The home screen's "Select" prompt.</summary>
    public string GetHomePrompt() => $"{Tr("Select")}: [ {InputPromptService.Instance.Binding("home_start")} ]";

    /// <summary><see cref="GetNavPrompt"/> as BBCode with button images of the given height.</summary>
    public string GetNavPromptRich(int height)
    {
        var prompts = InputPromptService.Instance;
        return $"{RichText(Tr("Navigate"))}: [lb] {prompts.GetRichBinding("ui_up", height)} / {prompts.GetRichBinding("ui_down", height)} [rb]   |   "
            + $"{RichText(Tr("Select"))}: [lb] {prompts.GetRichBinding("ui_accept", height)} [rb]   |   "
            + $"{RichText(Tr("Back"))}: [lb] {prompts.GetRichBinding("ui_cancel", height)} [rb]";
    }

    /// <summary><see cref="GetHomePrompt"/> as BBCode with button images of the given height.</summary>
    public string GetHomePromptRich(int height) =>
        $"{RichText(Tr("Select"))}: [lb] {InputPromptService.Instance.GetRichBinding("home_start", height)} [rb]";

    /// <summary>Escapes translated text for BBCode so brackets are shown, not read as tags.</summary>
    private static string RichText(string text)
    {
        var result = new StringBuilder();
        foreach (char c in text)
            result.Append(c switch { '[' => "[lb]", ']' => "[rb]", _ => c.ToString() });
        return result.ToString();
    }

    /// <summary>"Advance, Skip" for story scenes.</summary>
    public string GetStoryPrompt() =>
        $"{Tr("Advance")}: [ {InputPromptService.Instance.Binding("story_advance")} ]   |   "
        + $"{Tr("Skip")}: [ {InputPromptService.Instance.Binding("story_skip")} ]";

    /// <summary>An animated notice at the top of the screen.</summary>
    public void ShowGamepadToast(string message)
    {
        if (Headless)
            return;
        var canvas = new CanvasLayer { Layer = 100 };
        var margin = new MarginContainer();
        margin.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        margin.AddThemeConstantOverride("margin_top", 20);
        margin.AddThemeConstantOverride("margin_left", 300);
        margin.AddThemeConstantOverride("margin_right", 300);
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.15f, 0.25f, 0.95f),
            BorderColor = new Color(0.0f, 0.9f, 1.0f, 0.9f),
            ContentMarginTop = 8,
            ContentMarginBottom = 8,
            ContentMarginLeft = 16,
            ContentMarginRight = 16,
        };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(6);
        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", style);
        var label = new Label
        {
            Text = message,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.AddThemeColorOverride("font_color", new Color(0.0f, 1.0f, 0.8f));
        label.AddThemeFontSizeOverride("font_size", 20);
        panel.AddChild(label);
        margin.AddChild(panel);
        canvas.AddChild(margin);
        GetTree().Root.AddChild(canvas);

        Tween tween = canvas.CreateTween();
        tween.TweenProperty(margin, "modulate:a", 1.0f, 0.3).From(0.0f);
        tween.TweenInterval(2.5);
        tween.TweenProperty(margin, "modulate:a", 0.0f, 0.5);
        tween.TweenCallback(Callable.From(canvas.QueueFree));
    }

    /// <summary>Sets the script fonts and the sci-fi font fallbacks for a locale.</summary>
    public void UpdateFontForLocale(string localeCode)
    {
        string locale = LocaleService.Canonical(localeCode);
        bool arabic = locale == "arabic";
        var cairo = GD.Load<Font>("res://assets/fonts/Cairo.ttf");
        var arabicFont = GD.Load<Font>("res://assets/fonts/NotoSansArabic.ttf");
        var noto = GD.Load<Font>(LocaleService.FontPath(locale));

        var fallbacks = new Godot.Collections.Array<Font>();
        if (noto != null)
            fallbacks.Add(noto);
        if (arabicFont != null && arabicFont != noto)
            fallbacks.Add(arabicFont);

        if (arabic && cairo != null)
            ThemeDB.FallbackFont = cairo;
        else if (noto != null)
            ThemeDB.FallbackFont = noto;

        // The roster theme switches its own fonts for Arabic.
        if (ResourceLoader.Exists(ThemePath) && GD.Load(ThemePath) is Theme theme)
        {
            if (arabic && cairo != null)
            {
                theme.DefaultFont = cairo;
                foreach (string type in new[] { "Label", "Button", "LineEdit" })
                    theme.SetFont("font", type, cairo);
            }
            else
            {
                var medium = GD.Load<Font>("res://assets/fonts/Rajdhani-Medium.ttf");
                var bold = GD.Load<Font>("res://assets/fonts/Rajdhani-Bold.ttf");
                if (medium != null)
                {
                    theme.DefaultFont = medium;
                    theme.SetFont("font", "Label", medium);
                }
                if (bold != null)
                    theme.SetFont("font", "Button", bold);
            }
        }

        if (fallbacks.Count == 0)
            return;
        foreach (string path in new[]
        {
            Orbitron, "res://assets/fonts/Rajdhani-Bold.ttf",
            "res://assets/fonts/Rajdhani-Medium.ttf", "res://assets/fonts/Rajdhani-Regular.ttf",
        })
        {
            if (ResourceLoader.Exists(path) && GD.Load(path) is FontFile font)
                font.Fallbacks = fallbacks;
        }
    }

    /// <summary>Applies and remembers a display mode.</summary>
    public void ApplyDisplayMode(string mode)
    {
        CurrentDisplayMode = mode;
        SaveUserSettings();
        switch (mode)
        {
            case "Windowed Fullscreen":
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Maximized);
                break;
            case "Windowed":
                var size = new Vector2I(1280, 720);
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                DisplayServer.WindowSetSize(size);
                DisplayServer.WindowSetPosition((DisplayServer.ScreenGetSize() - size) / 2);
                break;
            default:
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
                break;
        }
    }

    /// <summary>Loads the settings now and again whenever an account loads.</summary>
    private void ConnectAccountSettings()
    {
        if (SessionManager.Instance != null)
            SessionManager.Instance.AccountLoaded += _ => LoadSavedSettings();
        LoadSavedSettings();
    }

    /// <summary>Restores display, language and key preferences from the save (defaults without one).</summary>
    public void LoadSavedSettings()
    {
        LoadCustomKeybindings();
        Godot.Collections.Dictionary data = SessionManager.Instance.ReadState("user_settings");
        if (data.TryGetValue("display_mode", out Variant mode) && mode.VariantType == Variant.Type.String)
        {
            CurrentDisplayMode = mode.AsString();
            if (!Headless)
                ApplyDisplayMode(CurrentDisplayMode);
        }
        // Headless runs keep their start-up language whatever the player has picked.
        if (!Headless)
            ApplySavedLanguage(data);
    }

    /// <summary>Applies the language picked in Settings, or the system's when none was picked.</summary>
    public void ApplySavedLanguage(Godot.Collections.Dictionary data)
    {
        string picked = data.TryGetValue("language", out Variant value) && value.VariantType == Variant.Type.String
            ? value.AsString() : SystemLocale;
        var wanted = LocaleCatalog.Resolve(picked);
        if (LocaleCatalog.Resolve(TranslationServer.GetLocale()) != wanted)
            LocaleService.Instance.ApplyLocale(wanted.Key);
    }

    /// <summary>Remembers a language picked in Settings.</summary>
    public void SaveLanguage(string key) => SaveUserSetting("language", key);

    /// <summary>Saves the display mode.</summary>
    public void SaveUserSettings() => SaveUserSetting("display_mode", CurrentDisplayMode);

    /// <summary>Writes one saved setting, leaving the others.</summary>
    private static void SaveUserSetting(string key, string value)
    {
        Godot.Collections.Dictionary data = SessionManager.Instance.ReadState("user_settings");
        data[key] = value;
        if (!SessionManager.Instance.WriteState("user_settings", data))
            GD.PushWarning("Settings were not saved: the local save is not loaded yet.");
    }

    /// <summary>Restores keyboard mappings from the save.</summary>
    public void LoadCustomKeybindings() =>
        InputPromptService.Instance.ApplyKeyboardBindings(SessionManager.Instance.ReadState("user_keybindings"));

    /// <summary>Saves keyboard bindings without touching controller bindings.</summary>
    public void SaveCustomKeybindings()
    {
        if (!SessionManager.Instance.WriteState("user_keybindings", InputPromptService.Instance.CaptureKeyboardBindings()))
            GD.PushWarning("Keybindings were not saved: sign in to keep them on your account.");
        InputPromptService.Instance.NotifyBindingsChanged();
    }

    /// <summary>An MP3 stream set to loop, from the imported resource or the file itself; null if neither.</summary>
    public AudioStream LoadMp3Stream(string path)
    {
        if (ResourceLoader.Exists(path) && GD.Load(path) is AudioStream loaded)
        {
            if (loaded is AudioStreamMP3 imported)
                imported.Loop = true;
            return loaded;
        }
        string global = ProjectSettings.GlobalizePath(path);
        if (!Godot.FileAccess.FileExists(global))
            return null;
        byte[] bytes = Godot.FileAccess.GetFileAsBytes(global);
        return bytes.Length == 0 ? null : new AudioStreamMP3 { Data = bytes, Loop = true };
    }

    /// <summary>
    /// Plays a Wardline score cue on the Music bus, looping, at its measured gain. Asking for the cue
    /// already playing does nothing, so music carries on between related screens.
    /// </summary>
    public void PlayScore(string cue)
    {
        string path = $"res://assets/music/wardline/{cue}.ogg";
        if (MenuMusicPlayer is { Playing: true, Stream: not null } && MenuMusicPlayer.Stream.ResourcePath == path)
            return;
        if (!ResourceLoader.Exists(path))
        {
            GD.PushWarning($"Global.PlayScore: no score file for cue '{cue}'");
            return;
        }
        if (MenuMusicPlayer == null)
        {
            // Keeps playing under screens that pause the tree.
            MenuMusicPlayer = new AudioStreamPlayer { Name = "ScorePlayer", Bus = "Music", ProcessMode = ProcessModeEnum.Always };
            AddChild(MenuMusicPlayer);
        }
        MenuMusicPlayer.Stream = GD.Load<AudioStream>(path);
        RegisterScorePlayer(MenuMusicPlayer, ScoreGainDb(path));
        MenuMusicPlayer.Play();
    }

    /// <summary>
    /// Stops the mission's own score and plays the results bed, 8 dB lower for the scorecard fanfare.
    /// </summary>
    public void PlayResultsScore(double fanfareSeconds)
    {
        foreach (AudioStreamPlayer player in _scorePlayers.Keys.ToList())
        {
            if (IsInstanceValid(player) && player != MenuMusicPlayer)
                player.Stop();
        }
        PlayScore("results");
        SetScoreDuck("fanfare", -8.0f);
        GetTree().CreateTimer(System.Math.Max(fanfareSeconds, 0.1)).Timeout += () => ClearScoreDuck("fanfare");
    }

    /// <summary>The bed for a campaign act (clamped to 1 to 3), used under spoken scenes.</summary>
    public void PlayCinematicScore(int act) => PlayScore($"cinematic-act-{Mathf.Clamp(act, 1, 3)}");

    /// <summary>Registers a music player at its base gain and applies any active ducks.</summary>
    public void RegisterScorePlayer(AudioStreamPlayer player, float baseDb)
    {
        _scorePlayers[player] = baseDb;
        ApplyScoreDucks();
    }

    /// <summary>Lowers every score player by a negative dB until cleared for the same source.</summary>
    public void SetScoreDuck(string source, float db)
    {
        _scoreDucks[source] = db;
        ApplyScoreDucks();
    }

    /// <summary>Removes one duck source.</summary>
    public void ClearScoreDuck(string source)
    {
        if (_scoreDucks.Remove(source))
            ApplyScoreDucks();
    }

    /// <summary>Sets each live score player to its base gain plus all ducks, dropping freed players.</summary>
    private void ApplyScoreDucks()
    {
        float total = _scoreDucks.Values.Sum();
        foreach (var (player, baseDb) in _scorePlayers.ToList())
        {
            if (!IsInstanceValid(player))
                _scorePlayers.Remove(player);
            else
                player.VolumeDb = baseDb + total;
        }
    }

    /// <summary>A score file's gain in dB; 0 when the table or entry is missing.</summary>
    private static float ScoreGainDb(string path)
    {
        Variant table = Json.ParseString(Godot.FileAccess.GetFileAsString("res://assets/audio/music_gain.json"));
        if (table.VariantType != Variant.Type.Dictionary
            || !table.AsGodotDictionary().TryGetValue("files", out Variant files)
            || !files.AsGodotDictionary().TryGetValue(path, out Variant entry))
            return 0.0f;
        return entry.AsGodotDictionary().TryGetValue("gain_db", out Variant gain) ? gain.AsSingle() : 0.0f;
    }

    /// <summary>The home screen's music: the same cue as the title and main menu.</summary>
    public void PlayHomeMusic() => PlayScore("menu");

    /// <summary>Title, menu, roster and mission selection music.</summary>
    public void PlayMenuMusic() => PlayScore("menu");

    /// <summary>Stops this node's score (a mission is taking over with its own player).</summary>
    public void StopMenuMusic() => MenuMusicPlayer?.Stop();

    /// <summary>Unlocks the mission after the one finished, never lowering progress.</summary>
    public void UnlockNextLevel(int currentLevel)
    {
        if (currentLevel >= UnlockedLevels && currentLevel < LevelCatalog.Count)
            UnlockedLevels = currentLevel + 1;
        else if (currentLevel == LevelCatalog.Count)
            GD.Print("Global: Campaign Complete! All sectors liberated.");
    }

    /// <summary>Lets a scene with its own instructions hide the prompt bar, and show it again.</summary>
    public void SetControlPromptVisible(bool visible)
    {
        Node node = IsInstanceValid(PromptLabel) ? PromptLabel.GetParent() : null;
        while (node != null && node is not CanvasLayer)
            node = node.GetParent();
        if (node is CanvasLayer canvas)
            canvas.Visible = visible;
    }
}
