class_name TitleLogo
extends RefCounted
## Resolves the localized 2D title artwork.

const _ENGLISH := "res://assets/images/axiom_force_title_2d.png"


## The localized title artwork path using the shared locale aliases, falling back to the English
## file. The file may not exist while the titles await SpriteCook regeneration
## (docs/ART_REGENERATION.md), so callers must check it before loading.
static func get_localized_title_2d_path() -> String:
	var lang := LocaleCatalog.resolve(TranslationServer.get_locale()).key
	if lang == "english":
		return _ENGLISH
	var candidate := "res://assets/images/axiom_force_title_2d_%s.png" % lang
	if ResourceLoader.exists(candidate) or FileAccess.file_exists(candidate):
		return candidate
	return _ENGLISH
