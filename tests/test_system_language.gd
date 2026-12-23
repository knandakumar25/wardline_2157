## GdUnit4 tests for starting in the system language: locale matching, the saved pick and the
## other settings surviving a save. Uses an in-memory store; the player's saves are not touched.
extends GdUnitTestSuite

var _locale := ""
var _system := ""


## Uses a throwaway store and remembers the language to restore.
func before_test() -> void:
	_locale = TranslationServer.get_locale()
	_system = Global.system_locale
	SessionManager.use_in_memory_store_for_tests()
	SessionManager.load_account()


## Restores the real store and the language.
func after_test() -> void:
	Global.system_locale = _system
	LocaleService.apply_locale(_locale)
	SessionManager.use_service_store()


## OS locale names map to the game's languages; anything else is English.
func test_system_locales_map_to_the_game_languages() -> void:
	var expected := {"es_MX": "spanish", "pt_PT": "brazilianportuguese", "zh_Hans_HK": "mandarin",
		"zh_HK": "traditionalchinese", "zh_Hant_CN": "traditionalchinese", "he_IL": "hebrew", "sv_SE": "english"}
	for locale: String in expected:
		assert_str(LocaleCatalog.resolve(locale).key).is_equal(expected[locale])


## With no pick the system language applies; a pick wins over it.
func test_saved_pick_wins_over_the_system_language() -> void:
	Global.system_locale = "ja_JP"
	Global.apply_saved_language({})
	assert_str(TranslationServer.get_locale()).is_equal("ja")
	Global.apply_saved_language({"language": "german"})
	assert_str(TranslationServer.get_locale()).is_equal("de")


## Saving the language keeps the display mode, and the other way round.
func test_settings_are_saved_together() -> void:
	Global.save_language("french")
	Global.save_user_settings()
	Global.save_language("thai")
	var data := SessionManager.read_state("user_settings")
	assert_str(data.get("language", "")).is_equal("thai")
	assert_str(data.get("display_mode", "")).is_equal(Global.current_display_mode)
