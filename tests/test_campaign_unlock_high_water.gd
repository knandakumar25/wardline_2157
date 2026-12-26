class_name TestCampaignUnlockHighWater
extends GdUnitTestSuite
## Runtime Level Select uses the same twelve-mission boundary as persisted progress and Continue.


func test_later_missions_unlock_without_replay_regression_or_a_thirteenth_mission() -> void:
	## Restore the shared autoload after exercising its real public completion callback.
	var global: Node = get_node("/root/Global")
	var previous: int = global.get("UnlockedLevels")
	global.set("UnlockedLevels", 9)
	global.call("UnlockNextLevel", 9)
	assert_int(global.get("UnlockedLevels")).is_equal(10)
	global.call("UnlockNextLevel", 10)
	assert_int(global.get("UnlockedLevels")).is_equal(11)
	global.call("UnlockNextLevel", 11)
	assert_int(global.get("UnlockedLevels")).is_equal(12)
	global.call("UnlockNextLevel", 5)
	assert_int(global.get("UnlockedLevels")).is_equal(12)
	global.call("UnlockNextLevel", 12)
	assert_int(global.get("UnlockedLevels")).is_equal(12)
	global.set("UnlockedLevels", previous)
