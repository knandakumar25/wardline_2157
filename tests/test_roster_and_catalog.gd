## GdUnit4 tests for the GDScript progression and locale rules (operative_roster.gd,
## level_catalog.gd, locale_catalog.gd, localized_template.gd). They port OperativeRosterTests and
## LocaleCatalogTests from NUnit.
extends GdUnitTestSuite


## A new campaign starts with only the story's lead.
func test_mission_one_starts_with_only_the_starter() -> void:
	var roster := OperativeRoster.for_level_start(1)
	assert_array(roster.unlocked()).is_equal(["Cyber Shogun"])
	assert_str(roster.active).is_equal("Cyber Shogun")


## Operatives join on the schedule in the catalog and are never lost later.
func test_squad_grows_with_mission_number() -> void:
	for row in [[2, 1], [3, 3], [4, 5], [5, 6]]:
		assert_int(OperativeRoster.for_level_start(row[0]).unlocked().size()).override_failure_message("mission %d" % row[0]).is_equal(row[1])


## Unlock fires once, aliases resolve to the registry name, and the signal reports it.
func test_unlock_is_idempotent_and_raises_once() -> void:
	var roster := OperativeRoster.for_level_start(2)
	var raised := [0]
	roster.operative_unlocked.connect(func(_name: String) -> void: raised[0] += 1)
	assert_bool(roster.unlock("oceanus")).is_true()
	assert_bool(roster.unlock("Oceanus")).is_false()
	assert_int(raised[0]).is_equal(1)
	assert_bool(roster.is_unlocked("Kiana")).is_true()


## A locked operative can never become active.
func test_set_active_refuses_locked_operatives() -> void:
	var roster := OperativeRoster.for_level_start(1)
	assert_bool(roster.set_active("Apex Titan")).is_false()
	assert_str(roster.active).is_equal("Cyber Shogun")


## Cycling wraps around only the unlocked operatives, in roster order, both directions.
func test_cycle_wraps_through_unlocked_only() -> void:
	var roster := OperativeRoster.for_level_start(3)  # Shogun, Oceanus, Titan
	assert_str(roster.cycle(1)).is_equal("Oceanus")
	assert_str(roster.cycle(1)).is_equal("Apex Titan")
	assert_str(roster.cycle(1)).is_equal("Cyber Shogun")
	assert_str(roster.cycle(-1)).is_equal("Apex Titan")
	# With a single operative there is nothing to swap to.
	assert_str(OperativeRoster.for_level_start(1).cycle(1)).is_equal("Cyber Shogun")


## Lessons for earlier joiners count as seen; the starter's lesson belongs to mission 1.
func test_lessons_are_seen_only_for_earlier_joiners() -> void:
	assert_bool(OperativeRoster.for_level_start(1).lesson_seen("Cyber Shogun")).is_false()
	var later := OperativeRoster.for_level_start(3)
	assert_bool(later.lesson_seen("Cyber Shogun")).is_true()
	assert_bool(later.lesson_seen("Oceanus")).is_true()
	later.unlock("Aura Phoenicia")
	assert_bool(later.lesson_seen("Aura Phoenicia")).is_false()
	later.mark_lesson_seen("Aura Phoenicia")
	assert_bool(later.lesson_seen("Aura Phoenicia")).is_true()


## Each operative owns exactly one distinct signature-ability tag.
func test_every_operative_has_a_distinct_ability_tag() -> void:
	var tags: Array = []
	for name in OperativeRoster.ROSTER_ORDER:
		var tag := OperativeRoster.ability_tag_of(name)
		assert_str(tag).is_not_empty()
		if not tags.has(tag):
			tags.append(tag)
	assert_int(tags.size()).is_equal(6)


## The core design rule: every ability a mission's required route needs belongs to an operative who
## has joined by the end of that mission (mid-mission joins are taught before their gate).
func test_required_abilities_are_available_by_their_mission() -> void:
	for level in LevelCatalog.all():
		var squad := OperativeRoster.for_level_start(level["number"])
		for name in level["grants"]:
			squad.unlock(name)
		for tag in level["abilities"]:
			assert_bool(squad.has_ability(tag)).override_failure_message("Mission %d requires '%s' but nobody owns it by its end" % [level["number"], tag]).is_true()


## The catalog is contiguous, clamps legacy values and links missions in order.
func test_catalog_is_contiguous_and_clamps() -> void:
	for i in LevelCatalog.count():
		assert_int(LevelCatalog.all()[i]["number"]).is_equal(i + 1)
	assert_int(LevelCatalog.clamp_number(0)).is_equal(1)
	assert_int(LevelCatalog.clamp_number(12)).is_equal(LevelCatalog.count())
	assert_bool(LevelCatalog.has_next(LevelCatalog.count())).is_false()
	assert_str(LevelCatalog.scene_path(1)).ends_with("level1.tscn")


## Only the intended operatives are granted, and each exactly once across the campaign.
func test_every_non_starter_operative_is_granted_exactly_once() -> void:
	var granted: Array = []
	for level in LevelCatalog.all():
		granted.append_array(level["grants"])
	var normalized: Array = []
	for name in granted:
		assert_bool(normalized.has(name)).is_false()
		normalized.append(OperativeRoster.normalize(name))
	normalized.sort()
	var expected: Array = OperativeRoster.ROSTER_ORDER.filter(func(n: String) -> bool: return n != OperativeRoster.STARTER)
	expected.sort()
	assert_array(normalized).is_equal(expected)


## Legacy catalog columns and all ISO names resolve to the same stable identities.
func test_all_seventeen_languages_round_trip_without_duplicate_selectors() -> void:
	var languages := LocaleCatalog.all()
	assert_int(languages.size()).is_equal(17)
	var names: Array = []
	for language in languages:
		assert_bool(names.has(language.display_name)).is_false()
		names.append(language.display_name)
		assert_object(LocaleCatalog.resolve(language.key)).is_same(language)
		assert_object(LocaleCatalog.resolve(language.iso.replace("_", "-"))).is_same(language)


## Region/script aliases preserve the two Chinese scripts and historical language codes.
func test_aliases_use_explicit_language_identity() -> void:
	for row in [["zh-Hant-HK", "traditionalchinese"], ["zh-Hans-SG", "mandarin"], ["zh-HK", "traditionalchinese"],
			["zh-CN", "mandarin"], ["zh", "mandarin"], ["iw-IL", "hebrew"], ["in-ID", "indonesian"],
			["fr-CA", "eurofrench"], ["pt-PT", "brazilianportuguese"], ["tr-TR", "turkish"], ["unsupported", "english"]]:
		assert_str(LocaleCatalog.resolve(row[0]).key).override_failure_message(row[0]).is_equal(row[1])


## Mandarin must never accidentally select Arabic through a substring match.
func test_script_font_and_direction_are_explicit() -> void:
	assert_str(LocaleCatalog.resolve("mandarin").font).is_equal("NotoSansCJKsc-Regular.otf")
	assert_str(LocaleCatalog.resolve("traditionalchinese").font).is_equal("NotoSansCJKtc-Regular.otf")
	var rtl: Array = []
	for language in LocaleCatalog.all():
		if language.rtl:
			rtl.append(language.key)
	rtl.sort()
	assert_array(rtl).is_equal(["arabic", "hebrew"])


## Named fields can reorder and repeat while user-supplied braces remain literal.
func test_placeholder_values_are_inserted_only_once() -> void:
	var values := {"name": "User {count}", "count": 3}
	assert_str(LocalizedTemplate.fill("{count}: {name} / {count}", values)).is_equal("3: User {count} / 3")
	assert_str(LocalizedTemplate.fill("{unknown}", values)).is_equal("{unknown}")
