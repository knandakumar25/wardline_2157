extends GdUnitTestSuite
## Checks that the shipped licence notices are current and that the export script ships them.

## The committed notices file.
const NOTICES := "res://THIRD_PARTY_NOTICES.txt"


## The notices name Godot, the Epic plugin and SDK, and every font file the game has.
func test_notices_cover_engine_plugin_and_fonts() -> void:
	var text := FileAccess.get_file_as_string(NOTICES).replace("\r\n", "\n")
	assert_str(text).contains(Engine.get_license_text().replace("\r\n", "\n").strip_edges())
	assert_str(text).contains("Delano Lourenco")
	assert_str(text).contains("Epic Online Services SDK")
	assert_str(text).contains("SIL OPEN FONT LICENSE Version 1.1")
	for file in DirAccess.get_files_at("res://assets/fonts"):
		if file.get_extension() in ["ttf", "otf"]:
			assert_str(text).contains(file.get_basename() + ": ")


## export.ps1 copies the notices beside the executable.
func test_export_script_ships_notices() -> void:
	assert_str(FileAccess.get_file_as_string("res://export.ps1")).contains("THIRD_PARTY_NOTICES.txt")
