class_name DistrictState
extends RefCounted
## State of a single district within a campaign: its era, reconstruction projects and available
## civilian services. Also holds the faction ids, tiers and HQ amenity ids the open world shares.

## Campaign era representing the historical and geopolitical status of a district.
enum DistrictEra { PRE_MISSION, AFTERMATH, LIBERATED }

## Relationship tiers with resistance organizations unlocking optional services, dialogue and sidegrades.
enum FactionTier { CONTACT, TRUSTED, PARTNER }

## Canonical identifiers for the four primary resistance factions.
const FACTION_CIVIC_RECOVERY := "civic_recovery"
const FACTION_INDEPENDENT_COURIERS := "independent_couriers"
const FACTION_RECLAMATION_GUILD := "reclamation_guild"
const FACTION_FREE_SIGNAL_COLLECTIVE := "free_signal_collective"

## Authored amenities for customizing the resistance headquarters.
const HQ_TACTICAL_HOLO_TABLE := "hq_tactical_holo_table"
const HQ_SQUAD_QUARTERS := "hq_squad_quarters"
const HQ_MEMORIAL_SHRINE := "hq_memorial_shrine"
const HQ_RECLAMATION_WORKBENCH := "hq_reclamation_workbench"
const HQ_SIGNAL_ARRAY := "hq_signal_array"
const HQ_AMENITIES: Array[String] = [
	HQ_TACTICAL_HOLO_TABLE, HQ_SQUAD_QUARTERS, HQ_MEMORIAL_SHRINE, HQ_RECLAMATION_WORKBENCH, HQ_SIGNAL_ARRAY]

var region_id: int = 0
var region_name: String = ""
var era: DistrictEra = DistrictEra.PRE_MISSION
## Chosen reconstruction project, or "".
var active_reconstruction_choice: String = ""
## Unlocked service ids (a set; matched case-insensitively by callers that lower-case the id).
var unlocked_services: Dictionary = {}


## Faction tier for a reputation score: 250+ is Partner, 100+ Trusted, otherwise Contact.
static func calculate_tier(points: int) -> FactionTier:
	if points >= 250:
		return FactionTier.PARTNER
	if points >= 100:
		return FactionTier.TRUSTED
	return FactionTier.CONTACT


## Computes the district era from campaign mission progression. After Mission 12, all districts
## transition into the Liberated reconstruction era.
static func determine_era(p_region_id: int, unlocked_campaign_mission: int) -> DistrictEra:
	if unlocked_campaign_mission > 12:
		return DistrictEra.LIBERATED
	# The mission after which each district's era moves on from PRE_MISSION.
	var threshold := 1
	match p_region_id:
		5: threshold = 1    # Historic Core & Little Tokyo (Mission 1)
		9: threshold = 2    # Concrete Wards & LA River (Mission 2)
		13: threshold = 3   # Alameda Rustrail Belt (Mission 3)
		10: threshold = 4   # Century Citadel Ring (Mission 4)
		6: threshold = 6    # Downtown LA Core (Mission 5/6)
		14: threshold = 7   # Vernon Foundry Basin (Mission 7)
		7: threshold = 8    # San Pedro Harbor (Mission 8)
		4: threshold = 8    # Topanga Canyon Preserve
		0: threshold = 9    # Angeles Crest Highlands (Mission 9)
		2: threshold = 10   # San Gabriel Peaks (Mission 10)
		12: threshold = 11  # Kurogane Ridge Escarpment (Mission 11)
	return DistrictEra.AFTERMATH if unlocked_campaign_mission > threshold else DistrictEra.PRE_MISSION
