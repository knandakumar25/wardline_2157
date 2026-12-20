extends Node
## The player's identity on this computer (autoload; no class_name, because a global class named
## like an autoload hides the autoload).
##
## Since 2026-12-16 there is no sign-in, no account server and no network call: the game always has
## one local player, and saves are kept in [LocalSaveStore].
##
## The node keeps its old name and shape ([member current_user], [signal profile_updated]) because
## the session manager, the menu gate and the operative progression all ask it whether a player is
## "ready". It now answers yes as soon as the game starts.

## Raised once, just after start-up, so subscribers (the session manager) load the local saves.
signal profile_updated

## The one local player: id (always 1), username (menu display name) and the unused email,
## first_name and last_name, kept empty. Never empty while the autoload is in the tree.
var current_user: Dictionary = {}


## Announces the local player after the whole autoload set exists.
func _ready() -> void:
	current_user = {"id": 1, "username": "Operative", "email": "", "first_name": "", "last_name": ""}
	# Deferred so SessionManager, which loads after this node, has subscribed before the signal fires.
	profile_updated.emit.call_deferred()
