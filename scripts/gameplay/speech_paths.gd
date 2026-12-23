class_name SpeechPaths
extends RefCounted
## Rules for where voice recordings live, shared by the players and by the tests that check every
## played recording has a level-matching gain (see VoiceGain in managers/voice_gain.gd).

## Number of AXIOM-7 briefing lines the story intro shows and voices.
const BRIEFING_LINE_COUNT := 4
## The deployment cinematic's AXIOM-7 narration, which leads straight into the briefing.
const DEPLOYMENT_NARRATION := "res://assets/cutscenes/deployment/narration.ogg"


## Resource path of a mission speech cue from its audio_path in cues.json.
static func cue_resource(audio_path: String) -> String:
	return "res://" + audio_path


## English recording of briefing line [param line] (1-based); voice stays English in every locale.
static func briefing(line: int) -> String:
	return "res://assets/speech/AXIOM-7/english/AXIOM-7-%d.mp3" % line
