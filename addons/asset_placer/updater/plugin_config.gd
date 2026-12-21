class_name PluginConfiguration
extends RefCounted

var version: AssetPlacerVersion


func _init(file_path: String):
	var config = ConfigFile.new()
	config.load(file_path)
	self.version = AssetPlacerVersion.new(config.get_value("plugin", "version", "unknown"))
