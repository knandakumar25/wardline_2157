## GdUnit4 tests for EnglishSpeechCatalog and MissionSpeechQueue (queue rules only; no audio is
## played and subtitles go to a fake mission).
extends GdUnitTestSuite


## A mission that records subtitles.
class FakeMission extends Node:
	var speech_suspended := false
	var shown: Array = []
	func show_speech_subtitle(text: String, seconds: float) -> void:
		shown.append([text, seconds])


## Real catalogue lookups work and unknown ids return null.
func test_catalog_lookup() -> void:
	var cue := EnglishSpeechCatalog.get_cue("m01.intro")
	assert_object(cue).is_not_null()
	assert_str(cue.classification).is_equal("speech")
	assert_object(EnglishSpeechCatalog.get_cue("no.such.cue")).is_null()
	assert_object(EnglishSpeechCatalog.find(cue.text)).is_same(cue)


## A cue queues once, can be forgotten and re-queued, and unknown ids are ignored.
func test_queue_dedupes() -> void:
	var mission := FakeMission.new()
	auto_free(mission)
	add_child(mission)
	var q := MissionSpeechQueue.new()
	q.mission = mission
	mission.add_child(q)
	q.enqueue("m01.intro")
	q.enqueue("m01.intro")
	q.enqueue("no.such.cue")
	assert_int(q.pending_count()).is_equal(1)
	q.forget("m01.intro")
	q.enqueue("m01.intro")
	assert_int(q.pending_count()).is_equal(2)
	q.cancel()
	assert_int(q.pending_count()).is_equal(0)
	assert_bool(q.busy()).is_false()


## The next cue starts on process and shows a subtitle; a suspended mission holds the queue.
func test_queue_starts_and_suspends() -> void:
	var mission := FakeMission.new()
	auto_free(mission)
	add_child(mission)
	var q := MissionSpeechQueue.new()
	q.mission = mission
	mission.add_child(q)
	mission.speech_suspended = true
	q.enqueue("m01.intro")
	q._process(0.1)
	assert_int(q.pending_count()).is_equal(1)
	mission.speech_suspended = false
	q._process(0.1)
	assert_int(q.pending_count()).is_equal(0)
	assert_str(q.current_cue_id()).is_equal("m01.intro")
	assert_int(mission.shown.size()).is_greater(0)
	q.cancel()
