class_name WorldText
extends RefCounted
## Localized world labels use stable English-source aliases; proper names have authored catalog entries.


## Resolves an English source phrase through the existing seventeen-language translation server.
static func get_text(source: String) -> String:
	return TranslationServer.translate(source)
