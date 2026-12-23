## GdUnit4 tests for the GDScript world save (world_save.gd, world_storage.gd, world_quest_rules.gd,
## side_mission_list.gd). They check that records written by the C# version still load, that the
## JSON layout is unchanged, and the travel/settle rules (ported from KyotoSaveTests,
## SideMissionsTests and WorldTests). Quest and operation payments (WorldTransactionService) are not
## covered here because that class is not converted yet.
extends GdUnitTestSuite

const FIXTURE := "res://tests/fixtures/csharp_world_saves.json"

var _store: InMemorySaveStore


## A fresh in-memory store per test, so tests never share slots.
func before_test() -> void:
	_store = InMemorySaveStore.new()


## Creates a slot that starts in Los Angeles after Mission 2 and returns its id.
func _create_campaign() -> int:
	var id := _store.create_slot("kyoto-save-fixture").id
	assert_str(WorldStorage.save_record(id, WorldSave.after_mission(2), _store)).is_empty()
	return id


## Records the C# version wrote load, validate, and write back with the same content.
func test_csharp_written_records_load_and_round_trip() -> void:
	var rows: Array = JSON.parse_string(FileAccess.get_file_as_string(FIXTURE))
	var home := WorldSave.from_json_dict(rows[0])
	assert_bool(home.valid()).is_true()
	assert_str(home.operative).is_equal("Oceanus")
	assert_int(home.mission).is_equal(3)
	assert_str(home.completed_quests["quest_ok_03"]).is_equal("choice_artisan_guild")
	assert_str(home.district_choices[5]).is_equal("choice_artisan_guild")
	assert_int(home.active_quests["quest_cw_01"]).is_equal(1)
	assert_bool(home.unlocked_vehicles.has("veh_utility_boat")).is_true()
	assert_float(home.world_time_minutes).is_equal(61.5)
	assert_int(home.faction_reputation["civic_recovery"]).is_equal(120)
	assert_int(home.operation_clears["side_op_palace_vault"]).is_equal(2)
	assert_bool(home.waypoint.equals(WorldPoint.new(44100, 44200))).is_true()
	var again := WorldSave.from_json_dict(JSON.parse_string(JSON.stringify(home.to_json_dict())))
	assert_bool(again.equals(home)).is_true()
	var kyoto := WorldSave.from_json_dict(rows[1])
	assert_bool(kyoto.valid()).is_true()
	assert_bool(kyoto.completed_quests.has("kq_gion_01")).is_true()
	assert_object(kyoto.completed_quests["kq_gion_01"]).is_null()


## Invalid records are rejected rather than accepted.
func test_invalid_records_are_rejected() -> void:
	var bad := WorldSave.after_mission(3)
	bad.mission = 13
	assert_bool(bad.valid()).is_false()
	bad = WorldSave.after_mission(3)
	bad.resume = "elsewhere"
	assert_bool(bad.valid()).is_false()
	bad = WorldSave.after_mission(3)
	bad.position = WorldPoint.new(-5, 10)
	assert_bool(bad.valid()).is_false()
	bad = WorldSave.after_mission(3)
	bad.world = "atlantis-v9"
	assert_bool(bad.valid()).is_false()
	assert_object(WorldSave.from_json_dict("not a record")).is_null()


## The legacy Kyoto identity still means Los Angeles.
func test_legacy_identity_is_los_angeles() -> void:
	var legacy := WorldSave.after_mission(2)
	legacy.world = WorldCatalog.LEGACY_IDENTITY
	assert_bool(legacy.valid()).is_true()
	assert_object(CityRegistry.for_identity(WorldCatalog.LEGACY_IDENTITY)).is_same(WorldCatalog.definition())


## Travel stores each city separately, resumes in the right one, and keeps city progress.
func test_travel_stores_each_city_separately_and_resumes_in_the_right_one() -> void:
	var session := _create_campaign()
	var home := WorldStorage.load_record(session, 3, _store)
	var kyoto_result := WorldStorage.travel(session, home, KyotoCity.definition(), _store)
	assert_str(kyoto_result["error"]).is_empty()
	assert_str(kyoto_result["arrival"].world).is_equal(KyotoCity.definition().identity)
	assert_str(WorldStorage.load_record(session, 3, _store).current_city).is_equal("kyoto")
	assert_str(WorldStorage.load_active(session, 3, _store).world).is_equal(KyotoCity.definition().identity)
	assert_bool(_store.get_slot(session).docs.has(WorldStorage.doc_key(KyotoCity.definition()))).is_true()

	# Complete a quest in Kyoto by hand (the quest payment service is not converted yet).
	var active := WorldStorage.load_active(session, 3, _store).with_quest_completed("kq_gion_01", null)
	assert_str(WorldStorage.save_record(session, active, _store)).is_empty()
	assert_bool(WorldStorage.load_active(session, 3, _store).completed_quests.has("kq_gion_01")).is_true()
	assert_bool(WorldStorage.load_record(session, 3, _store).completed_quests.has("kq_gion_01")).is_false()

	var back := WorldStorage.travel(session, active, WorldCatalog.definition(), _store)
	assert_str(back["arrival"].world).is_equal(WorldCatalog.IDENTITY)
	var resumed := WorldStorage.load_active(session, 3, _store)
	assert_str(resumed.world).is_equal(WorldCatalog.IDENTITY)
	assert_str(resumed.current_city).is_empty()

	var again := WorldStorage.travel(session, resumed, KyotoCity.definition(), _store)
	assert_bool(again["arrival"].completed_quests.has("kq_gion_01")).override_failure_message("Kyoto progress must survive leaving and returning.").is_true()


## Settling a mission merges into the existing record instead of replacing it.
func test_settle_return_keeps_quests_and_clears_the_city() -> void:
	var session := _create_campaign()
	var home := WorldStorage.load_record(session, 3, _store).with_quest_completed("quest_ok_01", null)
	home.current_city = "kyoto"
	home.active_vehicle = "veh_starter_bike"
	assert_str(WorldStorage.save_record(session, home, _store)).is_empty()
	var snapshot := _store.get_slot(session)
	var settled := WorldStorage.settle_return(snapshot, 4, "Cyber Shogun")
	assert_int(settled.mission).is_equal(4)
	assert_bool(settled.completed_quests.has("quest_ok_01")).is_true()
	assert_str(settled.active_vehicle).is_empty()
	assert_str(settled.current_city).is_empty()
	assert_str(settled.resume).is_equal("world")


## A missing slot reports an error instead of crashing.
func test_saving_to_a_missing_slot_reports_an_error() -> void:
	assert_str(WorldStorage.save_record(999, WorldSave.after_mission(1), _store)).is_not_empty()
	assert_object(WorldStorage.load_record(999, 1, _store)).is_null()
	assert_str(WorldStorage.save_record(-1, WorldSave.after_mission(1), _store)).is_not_empty()


## Quest availability follows the unlock rules: progress, prerequisite and recruited operative.
func test_quest_availability_rules() -> void:
	var state := WorldSave.after_mission(1)
	var recruited := func(_name: String) -> bool: return true
	var first := CityRegistry.find_quest("quest_ok_01")
	assert_bool(WorldQuestRules.is_available(first, state, 2, recruited)).is_true()
	assert_bool(WorldQuestRules.is_available(first, state, 1, recruited)).is_false()
	var second := CityRegistry.find_quest("quest_ok_02")
	assert_bool(WorldQuestRules.is_available(second, state, 2, recruited)).is_false()
	state = state.with_quest_completed("quest_ok_01", null)
	assert_bool(WorldQuestRules.is_available(second, state, 2, recruited)).is_true()
	assert_bool(WorldQuestRules.is_available(first, state, 2, recruited)).is_false()
	# A data-only quest is never offered.
	assert_bool(WorldQuestRules.is_available(CityRegistry.find_quest("quest_dt_01"), state, 9, recruited)).is_false()
	# Day and evening halves of the world clock.
	assert_bool(WorldQuestRules.is_day(10.0)).is_true()
	assert_bool(WorldQuestRules.is_day(30.0)).is_false()


## Kyoto's quests appear only in Kyoto, and all eight can be played through in order.
func test_kyoto_quests_only_appear_in_kyoto_and_all_can_be_played() -> void:
	var recruited := func(_name: String) -> bool: return true
	var los_angeles := WorldSave.after_mission(1)
	assert_bool(WorldQuestRules.tracked(los_angeles, "", 3, recruited).quest.id.begins_with("kq_")).is_false()
	var state := WorldSave.arrival_in(KyotoCity.definition(), 1, OperativeRoster.STARTER)
	assert_str(WorldQuestRules.tracked(state, "", 3, recruited).quest.id).starts_with("kq_")
	var done := {}
	var quests := KyotoCity.definition().content().quests
	for pass_number in 16:
		for quest: QuestModels.QuestDefinition in quests:
			if not done.has(quest.id) and WorldQuestRules.is_available(quest, state, 2, recruited):
				var choice: Variant = quest.branch_choices[0].choice_id if not quest.branch_choices.is_empty() else null
				state = state.with_quest_completed(quest.id, choice)
				done[quest.id] = true
	assert_int(done.size()).is_equal(8)
	assert_str(state.district_choices[3]).is_equal("choice_kyoto_pumps")


## The side missions list offers a city's operations only once the city is open and has a record.
func test_side_mission_list_rules() -> void:
	var recruited := func(name: String) -> bool: return name == "Cyber Shogun"
	var home := WorldSave.after_mission(1)
	var none := func(_city: WorldDefinition) -> WorldSave: return null
	var entries := SideMissionList.entries(home, recruited, none)
	# Los Angeles' four built operations are listed; no other city has a record.
	assert_int(entries.size()).is_equal(4)
	assert_int(SideMissionList.entries(null, recruited, none).size()).is_equal(0)
	var with_kyoto := func(city: WorldDefinition) -> WorldSave:
		return WorldSave.arrival_in(city, 1, "Cyber Shogun") if city == KyotoCity.definition() else null
	assert_int(SideMissionList.entries(home, recruited, with_kyoto).size()).is_equal(5)
