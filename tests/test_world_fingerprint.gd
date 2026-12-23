## GdUnit4 test for the GDScript open-world data. It ports WorldFingerprintTests and the content
## checks: the text description of every city, the Los Angeles catalogs and sampled generated chunks
## must hash to the value recorded from the C# implementation, so any drift in geography, quests,
## dialogue or generated props fails here.
extends GdUnitTestSuite

## SHA-256 (lower-case hex) of the description the C# implementation produced on 2026-12-20.
const EXPECTED_SHA256 := "3d32b7d989ac64d7b56ee4dd151fb6210a54fda045874d9a20d86e8da9e56f42"


## The whole world description matches the recorded C# hash.
func test_world_data_matches_the_recorded_csharp_fingerprint() -> void:
	var text := WorldDump.describe()
	assert_int(text.count("\n")).is_equal(10125)
	assert_str(text.sha256_text()).is_equal(EXPECTED_SHA256)


## The catalog sizes stated in the design documents hold.
func test_catalog_sizes() -> void:
	assert_int(WorldContentCatalog.quests().size()).is_equal(72)
	assert_int(WorldContentCatalog.residents().size()).is_equal(48)
	assert_int(WorldContentCatalog.interiors().size()).is_equal(18)
	assert_int(WorldContentCatalog.pockets().size()).is_equal(64)
	assert_int(WorldContentCatalog.challenges().size()).is_equal(48)
	assert_int(WorldContentCatalog.side_operations().size()).is_equal(16)
	assert_int(WorldQuestRules.playable_quests().size()).is_equal(8)
	assert_int(CityRegistry.all().size()).is_equal(11)
