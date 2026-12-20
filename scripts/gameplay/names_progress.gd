class_name NamesProgress
extends LaterMissionProgress
## Mission 5 (Names Without Numbers): scene-local identity-recovery ledger. Protected records are
## events, never damageable actors. Extraction opens after the civilian commit.


func _configure() -> void:
	objectives = ["phase", "signal", "coolant", "maintenance", "record:1", "record:2", "record:3",
		"isolate", "defense:1", "defense:2", "defense:3", "commit", "extract"]
	formations = ["service1", "service2", "hall1", "hall2", "hall3", "utility1", "utility2", "utility3",
		"archive1a", "archive1b", "archive2a", "archive2b", "archive3a", "archive3b", "core1", "core2", "core3"]
	slots = 3
	extract_requires = "commit"
	start_rules = {"service1": "", "service2": "", "hall1": "phase", "hall2": "phase", "hall3": "phase",
		"utility1": "signal", "utility2": "signal", "utility3": "signal", "archive1a": "maintenance",
		"archive1b": "maintenance", "archive2a": "record:1", "archive2b": "record:1",
		"archive3a": "record:2", "archive3b": "record:2", "core1": "isolate", "core2": "defense:1",
		"core3": "defense:2"}
	complete_rules = {
		"phase": {"cleared": ["service1", "service2"]},
		"signal": {"cleared": ["hall1", "hall2", "hall3"]},
		"coolant": {"cleared": ["utility1", "utility2"]},
		"maintenance": {"cleared": ["utility3"]},
		"record:1": {"cleared": ["archive1a", "archive1b"]},
		"record:2": {"cleared": ["archive2a", "archive2b"]},
		"record:3": {"cleared": ["archive3a", "archive3b"]},
		"defense:1": {"cleared": ["core1"]},
		"defense:2": {"cleared": ["core2"]},
		"defense:3": {"cleared": ["core3"]}}
