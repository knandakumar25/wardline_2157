extends Node
## Shared locale service (autoload; no class_name, because a global class named like an autoload hides the autoload). Changes presentation only, without replacing scenes or
## touching speech players.

## Raised after fonts and narrative metadata have changed; listeners may refresh text without
## replaying events.
signal language_changed(catalog_name: String)

## Reviewed English-source aliases (source text -> alias text); loaded once on first use.
static var _source_aliases: Dictionary = {}
static var _aliases_loaded: bool = false


## Loads reviewed English-source aliases; arbitrary external text is never added to this table.
static func _load_source_aliases() -> Dictionary:
	if not _aliases_loaded:
		_aliases_loaded = true
		const PATH := "res://assets/translations/source_aliases.json"
		if FileAccess.file_exists(PATH):
			var parsed: Variant = JSON.parse_string(FileAccess.get_file_as_string(PATH))
			if parsed is Dictionary:
				_source_aliases = parsed
	return _source_aliases


## Adds only available translations as native English-source aliases so static labels refresh in
## place.
func register_source_aliases(translation: Translation) -> void:
	# CSV resources may be OptimizedTranslation, which is immutable. Keep aliases in a separate
	# normal Translation rather than mutating imports.
	var aliases := Translation.new()
	aliases.locale = iso(translation.locale)
	var table := _load_source_aliases()
	for key in table:
		var value: String = translation.get_message(table[key])
		if not value.strip_edges().is_empty() and String(translation.get_message(key)).is_empty():
			aliases.add_message(key, value)
	TranslationServer.add_translation(aliases)


## Returns the shared language selector contents used by game Settings (display name -> key).
func get_languages() -> Dictionary:
	var result := {}
	for language in LocaleCatalog.all():
		result[language.display_name] = language.key
	return result


## Returns the canonical narrative/catalog filename for either a legacy or ISO locale.
func canonical(locale: String) -> String:
	return LocaleCatalog.resolve(locale).key


## Returns the ISO alias used by Godot's text shaping and translation matching.
func iso(locale: String) -> String:
	return LocaleCatalog.resolve(locale).iso


## Returns the bundled font for an explicit language identity, avoiding substring collisions such
## as Mandarin/Arabic.
func font_path(locale: String) -> String:
	return "res://assets/fonts/" + LocaleCatalog.resolve(locale).font


## Allows layout code to use the same explicit direction table.
func is_rtl(locale: String) -> bool:
	return LocaleCatalog.resolve(locale).rtl


## Applies ISO locale, fonts and narrative in place. Cue IDs, audio position and campaign state are
## untouched.
func apply_locale(locale: String) -> void:
	var language := LocaleCatalog.resolve(locale)
	TranslationServer.set_locale(language.iso)
	if not is_inside_tree():
		return
	var global := get_node_or_null("/root/Global")
	if global:
		global.update_font_for_locale(language.key)
	var narrative := get_node_or_null("/root/NarrativeManager")
	if narrative:
		narrative.reload_for_locale(language.key)
	if global:
		global.update_prompt_text()
	WildfireText.refresh_bindings()
	language_changed.emit(language.key)
