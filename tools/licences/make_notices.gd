extends SceneTree
## Writes THIRD_PARTY_NOTICES.txt at the project root: the licence notices that must travel with the game.
## export.ps1 copies that file beside the exported executable. Run again after upgrading Godot, a
## shipped add-on or a font:
##   godot --headless --path . -s res://tools/licences/make_notices.gd
## Exits with code 1, writing nothing, when a source licence file or a font's copyright line is missing.

## Where the notices are written.
const OUTPUT := "res://THIRD_PARTY_NOTICES.txt"
## Folder of the game's fonts; all are under the SIL Open Font License.
const FONT_DIR := "res://assets/fonts"
## Full text of the SIL Open Font License 1.1, taken from the Noto CJK licence file.
const OFL_TEXT := "res://assets/fonts/NotoSansCJK-LICENSE.txt"
## Licence files of shipped add-ons and their bundled assets, as [heading, path] pairs.
const FILES := [
	["Epic Online Services Godot plugin (EOSG)", "res://addons/epic-online-services-godot/LICENSE.md"],
	["gohud", "res://addons/gohud/LICENSE"],
	["gohud: third-party notices", "res://addons/gohud/THIRD_PARTY_NOTICES.md"],
	["Cinzel font (bundled with gohud)", "res://addons/gohud/assets/fonts/cinzel/OFL.txt"],
	["Roboto font (bundled with gohud)", "res://addons/gohud/assets/fonts/roboto/OFL.txt"],
	["Phantom Camera", "res://addons/phantom_camera/LICENSE"],
]

## Set when a source is missing, so that a partial file is never written.
var _failed := false


## Builds the whole document, writes it and quits.
func _init() -> void:
	var parts: PackedStringArray = [
		"Wardline 2157: third-party notices",
		"This game includes the software and fonts listed below, under the licences shown.",
	]
	parts.append(_heading("Godot Engine") + Engine.get_license_text())
	parts.append(_heading("Components inside Godot Engine") + _godot_components())
	for entry in FILES:
		parts.append(_heading(entry[0]) + _read(entry[1]))
	parts.append(_heading("Epic Online Services SDK")
			+ "Epic Online Services SDK (c) Epic Games, Inc. Used under the Epic Online Services terms.")
	parts.append(_heading("Fonts (SIL Open Font License 1.1)") + _font_copyrights() + "\n\n" + _read(OFL_TEXT))
	if not _failed:
		var file := FileAccess.open(OUTPUT, FileAccess.WRITE)
		file.store_string("\n\n".join(parts) + "\n")
	quit(1 if _failed else 0)


## A section title with a rule above it.
static func _heading(title: String) -> String:
	return "%s\n%s\n\n" % ["=".repeat(72), title]


## The text of a licence file; marks the run as failed when it is missing or empty.
func _read(path: String) -> String:
	var text := FileAccess.get_file_as_string(path).strip_edges()
	if text.is_empty():
		push_error("Missing licence file: " + path)
		_failed = true
	return text


## Copyright holders of every component compiled into Godot, followed by the full licence texts.
static func _godot_components() -> String:
	var lines: PackedStringArray = []
	for component: Dictionary in Engine.get_copyright_info():
		lines.append(component["name"])
		for part: Dictionary in component["parts"]:
			for holder: String in part["copyright"]:
				lines.append("  (c) " + holder)
			lines.append("  Licence: " + part["license"])
	var licences := Engine.get_license_info()
	for name: String in licences:
		lines.append("\n--- %s ---\n%s" % [name, licences[name]])
	return "\n".join(lines)


## One line per game font with the copyright notice stored inside the font file.
func _font_copyrights() -> String:
	var lines: PackedStringArray = []
	for file in DirAccess.get_files_at(FONT_DIR):
		if not file.get_extension() in ["ttf", "otf"]:
			continue
		var holder := ""
		var font: Font = load(FONT_DIR.path_join(file))
		var names: Dictionary = font.get_ot_name_strings()
		for language: String in names:
			holder = names[language].get("copyright", holder)
		if holder.is_empty():
			push_error("No copyright line in font: " + file)
			_failed = true
		lines.append("%s: %s" % [file.get_basename(), holder])
	return "\n".join(lines)
