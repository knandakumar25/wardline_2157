# C# to GDScript conversion tracker

Method, agreed 2026-12-20: write each new `.gd` beside its `.cs` (snake_case file, same `class_name`) and leave scenes, autoloads and the C# alone until the final switch, so the game keeps working. A GDScript class and a C# class of the same name coexist. At the switch: point scenes and autoloads at the `.gd` files, update GDScript callers to snake_case method names, delete every `.cs` except `scripts/eos/`, delete `GdGain.cs` and `LevelCatalogBridge.cs`, and port the NUnit tests to GdUnit4.

Rules learned:
- **Autoload scripts get no `class_name`** (`LocaleService`, `InputPromptService`, `SessionManager`, `AuthManager`, `UISoundManager`, `CharacterProgressionManager`): a global class named like an autoload hides the autoload and breaks every script that uses it. Found 2026-12-20.
- Saves keep the C# file layout (PascalCase keys, HMAC over the `data` text) so existing saves load.
- Stores are synchronous in GDScript; callers may still `await` them.
- Mission `music_path` stays a literal string (`docs/agents/godot.md`); `tools/assets/music_gain.py` and the music gain test must read the GDScript form at the switch.
- `WildfireText` texts are a format string with `{0}` placeholders plus an args array (GDScript has no interpolated-string type); `{{`/`}}` are literal braces; `{0:N0}`-style specifiers are not supported, so format numbers first. Methods: `get_text`, `set_text`, `bind`, `interpolate`, `format_named` (was `Format`, fields `{name}`), `display_value`, `key_value`, `template_value`, `binding`, `refresh_bindings`.
- `WildfireText.binding` calls `InputPromptService.binding(action, pad)`; that autoload is still C# until the switch, so the call only works after `InputPromptService` is converted.
- Dead C# (no scene, script or doc uses it; skipped, owner to decide): `FallingTurtle`, `MissionSummaryUI`, `GameOverUI`, `NeonPulseManager`, `CombatSoundManager`.
- Input prompt names (GDScript callers change at the switch): `InputPromptService.SetPromptContext`->`set_prompt_context`, `Context`->`context`, `ContextActions`->`context_actions`, `PromptsChanged`->`prompts_changed`, `IsGamepad`->`is_gamepad`, `GetBinding`->`get_binding`, `GetContextText`->`get_context_text`, `GetRichContextText`->`get_rich_context_text`, `SetActionButton`->`set_action_button`, `ObserveInput`->`observe_input`. Enums are in `PromptTypes`; static text helpers (`detect_family`, `button_label`) are in `InputPromptLabels`, not on the autoload. `ControllerGlyphCatalog.forced_set`/`platform_set` return `GlyphSet.NONE` instead of null. `InputGlyphText.Set` is `set_label`, `Plain` is `plain`.
- C# `event`s become GDScript `signal`s; `Task` methods become plain functions.
- Check scripts with the compile check (`check_scripts_compile.gd`, scoped to `res://scripts`) after `--import`.

Status values: `written` = the twin exists (compiled at least once, not yet switched); blank = not started. The three gain tables were converted first and their `.cs` deleted.
