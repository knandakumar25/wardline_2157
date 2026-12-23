class_name InputBootstrap
extends Node
## Compatibility node; the prompt autoload installs defaults before saved bindings.


## Makes sure the default input actions exist, without rebuilding any remapped keys.
func _ready() -> void:
	InputActionDefaults.initialize()
