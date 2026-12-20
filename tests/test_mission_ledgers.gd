## GdUnit4 tests for the mission ledger rules ported from C#: AegisProgress, WildfireProgress,
## ProtectedCrossing and SpeechPaths. Pure rules; nothing here plays a mission.
extends GdUnitTestSuite


## The Aegis objective chain is ordered, and prerequisites include selected formations.
func test_aegis_order_and_prerequisites() -> void:
	var p := AegisProgress.new()
	assert_bool(p.complete("recruit:surya")).is_false()
	assert_bool(p.complete("interlock:approach")).is_false() # needs encounter s1-3
	assert_bool(p.complete("encounter:s1-3")).is_true()
	assert_bool(p.complete("encounter:s1-3")).is_false() # no duplicates
	assert_bool(p.complete("interlock:approach")).is_true()
	assert_str(p.current_objective()).is_equal("recruit:surya")
	assert_bool(p.complete("not:an:id")).is_false()


## Extraction needs every objective, and there are fourteen finite formations.
func test_aegis_extract_and_counts() -> void:
	var p := AegisProgress.new()
	assert_int(AegisProgress.encounters().size()).is_equal(14)
	assert_bool(p.can_extract()).is_false()
	assert_str(p.current_objective()).is_equal("interlock:approach")


## Rewards only authored slots, once.
func test_aegis_reward_once() -> void:
	var p := AegisProgress.new()
	assert_bool(p.reward("s1-1:0")).is_true()
	assert_bool(p.reward("s1-1:0")).is_false()
	assert_bool(p.reward("nonsense")).is_false()
	assert_bool(p.reward("boss:voss")).is_true()


## Wildfire events need their prerequisites; rescued counts only completed groups.
func test_wildfire_ledger() -> void:
	var p := WildfireProgress.new()
	assert_bool(p.complete("rescue:overpass")).is_false()
	assert_bool(p.complete("encounter:overpass-exit")).is_true()
	assert_bool(p.complete("route:overpass")).is_true()
	assert_bool(p.complete("rescue:overpass")).is_true()
	assert_int(p.rescued()).is_equal(1)
	assert_bool(p.can_extract()).is_false()
	assert_bool(p.reward("m1")).is_true()
	assert_bool(p.reward("m1")).is_false()


## A protected left-to-right crossing counts once; retreat, expiry and teleports abandon it.
func test_protected_crossing() -> void:
	var c := ProtectedCrossing.new(100, 200, -50, 50, 40)
	assert_bool(c.sample(80, 0, true)).is_false()
	assert_bool(c.sample(110, 0, true)).is_false()
	assert_bool(c.sample(150, 0, true)).is_false()
	assert_bool(c.sample(190, 0, true)).is_false()
	assert_bool(c.sample(210, 0, true)).is_true()
	# Protection lapsing mid-crossing abandons it.
	var d := ProtectedCrossing.new(100, 200, -50, 50, 40)
	d.sample(80, 0, true)
	d.sample(110, 0, true)
	d.sample(150, 0, false)
	assert_bool(d.sample(210, 0, true)).is_false()
	# A teleport (step above the maximum) never counts.
	var e := ProtectedCrossing.new(100, 200, -50, 50, 40)
	e.sample(80, 0, true)
	e.sample(110, 0, true)
	assert_bool(e.sample(260, 0, true)).is_false()


## Speech paths keep their shape.
func test_speech_paths() -> void:
	assert_str(SpeechPaths.briefing(2)).is_equal("res://assets/speech/AXIOM-7/english/AXIOM-7-2.mp3")
	assert_str(SpeechPaths.cue_resource("assets/x.ogg")).is_equal("res://assets/x.ogg")
	assert_int(SpeechPaths.BRIEFING_LINE_COUNT).is_equal(4)
