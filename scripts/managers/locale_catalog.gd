class_name LocaleCatalog
extends RefCounted
## Stable language identities shared by Settings, browser handoff, fonts and narrative data; never
## persisted as operative IDs.

## Catalog column, Godot ISO locale, selector label and script-specific font. RTL applies to
## written layout only.
class Language:
	var key: String
	var iso: String
	var display_name: String
	var rtl: bool
	var font: String

	## Creates one language row.
	func _init(p_key: String, p_iso: String, p_display_name: String, p_rtl: bool = false, p_font: String = "NotoSans-Regular.ttf") -> void:
		key = p_key
		iso = p_iso
		display_name = p_display_name
		rtl = p_rtl
		font = p_font

static var _all: Array[Language] = []


## The existing seventeen languages, in catalog order. Native names remain readable before
## selecting a language.
static func all() -> Array[Language]:
	if _all.is_empty():
		_all = [
			Language.new("english", "en", "English"),
			Language.new("spanish", "es", "Spanish (Español)"),
			Language.new("eurofrench", "fr", "French (Français)"),
			Language.new("brazilianportuguese", "pt_BR", "Portuguese (Português)"),
			Language.new("german", "de", "German (Deutsch)"),
			Language.new("italian", "it", "Italian (Italiano)"),
			Language.new("polish", "pl", "Polish (Polski)"),
			Language.new("arabic", "ar", "Arabic (العربية)", true, "Cairo.ttf"),
			Language.new("turkish", "tr", "Turkish (Türkçe)"),
			Language.new("japanese", "ja", "Japanese (日本語)", false, "NotoSansCJKjp-Regular.otf"),
			Language.new("korean", "ko", "Korean (한국어)", false, "NotoSansCJKkr-Regular.otf"),
			Language.new("mandarin", "zh_CN", "Simplified Chinese (简体中文)", false, "NotoSansCJKsc-Regular.otf"),
			Language.new("hebrew", "he", "Hebrew (עברית)", true, "NotoSansHebrew.ttf"),
			Language.new("traditionalchinese", "zh_TW", "Traditional Chinese (繁體中文)", false, "NotoSansCJKtc-Regular.otf"),
			Language.new("indonesian", "id", "Indonesian (Bahasa Indonesia)"),
			Language.new("vietnamese", "vi", "Vietnamese (Tiếng Việt)"),
			Language.new("thai", "th", "Thai (ไทย)", false, "NotoSansThai.ttf"),
		]
	return _all


## Normalizes legacy catalog names and ISO/script/region aliases; unsupported locales resolve to
## English.
static func resolve(locale: String) -> Language:
	var languages := all()
	var value := locale.strip_edges().replace("-", "_").to_lower()
	for language in languages:
		if value == language.key or value == language.iso.to_lower():
			return language
	if value == "french":
		return languages[2]
	if value == "portuguese":
		return languages[3]
	var code := value.split("_")[0]
	if code == "zh":
		# A stated script wins over the region: zh_Hans_HK is Simplified.
		var traditional: bool = "hant" in value or (not "hans" in value and ("tw" in value or "hk" in value or "mo" in value))
		return languages[13] if traditional else languages[11]
	if code == "iw":
		return languages[12]
	if code == "in":
		return languages[14]
	for language in languages:
		if code == language.iso.split("_")[0]:
			return language
	return languages[0]
