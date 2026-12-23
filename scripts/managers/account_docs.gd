class_name AccountDocs
extends RefCounted
## The account's documents (settings, key bindings, prompt style, operative progression), cached in
## memory after start-up so synchronous callers can read them. Needs no engine state, so tests can
## fill it directly. [SessionManager] loads and saves it through the store.

## document key -> JSON text.
static var _docs: Dictionary = {}
## True once the account's documents have been loaded.
static var loaded: bool = false


## The JSON of one document, or "" when the account has none (see [method has]).
static func get_doc(key: String) -> String:
	return _docs.get(key, "")


## True when the cache holds a document under [param key].
static func has(key: String) -> bool:
	return _docs.has(key)


## Stores one document in the cache (the caller sends it to the store).
static func set_doc(key: String, json: String) -> void:
	_docs[key] = json


## Replaces the whole cache with a freshly loaded account and marks it loaded.
static func replace_all(docs: Dictionary) -> void:
	_docs = docs.duplicate()
	loaded = true


## Forgets everything (sign-out).
static func clear() -> void:
	_docs.clear()
	loaded = false
