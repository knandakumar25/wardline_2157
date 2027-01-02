# Wardline 2157 soundtrack

The score uses one stable cue ID per destination. Audio lives in `assets/music/wardline/`. [Production records](wardline_score_production.json) list the prompt, seed, renderer and model, trim points, decoded measurements, and SHA-256 for each master.

| Cue IDs | Gameplay use |
| --- | --- |
| `mission-01`–`mission-04` | Act I missions. Breakbeats, industrial percussion, and a recurring four-note figure. |
| `mission-05`–`mission-07` | Act II missions. Darker synths, hydraulic percussion, and machinery rhythms. |
| `mission-08`–`mission-12` | Act III missions. Wider electronic and orchestral textures. |
| `cinematic-act-1`–`cinematic-act-3` | Spoken scenes, including standalone and in-mission cinematics, deployment, and briefings. |
| `menu` | Title, main menu, roster, upgrades, and mission selection. Loading uses the same cue at a lower level. |
| `exploration`, `side-operation` | City exploration and optional operations, including the isometric variant. |
| `results`, `act-card` | Campaign and city operation completion, act results, and standalone act cards. The existing scorecard fanfare plays over the score. |
| `credits` | One pass after continuing from Mission 12 results. The last samples or Skip lead to Main Menu and unload the mission. |

The first two pilots used local ACE-Step 1.5 on loopback port 18003. The gameplay pilot decoded to 100.588 seconds at −29.0 LUFS and −15.2 dBTP. The dialogue pilot decoded to 61.714 seconds at −35.9 LUFS and −16.0 dBTP. Both passed the production tool’s waveform seam check before the remaining cues entered generation. The recurring D–F–E–A figure and its transpositions were specified in the composition prompts.

The local renderer was `acestep.cpp` revision `9eb75e8` from the ACE-Step Studio Windows release, with the ACE-Step 1.5 Turbo Q5_K_M model, staged Vulkan loading, and flash attention disabled. The production tool uses the renderer’s native loopback job API. With FFmpeg on PATH and the renderer running, use `python tools/assets/wardline_score.py --port 18003 --cache <scratch-directory> --pilots`, then run the same command without `--pilots`. The same cache retains finished renders and job receipts. [Renderer release](https://github.com/timoncool/ACE-Step-Studio/releases/tag/v4.0.2)

## Playback and mix

Wardline uses a score player on the Music bus (`Global`'s `ScorePlayer`, plus each mission's own player). It keeps the menu playhead between related screens and resumes an interrupted mission at the saved position when its arrival scene ends. Cinematic seeks reposition the bed as well as the scene. Pause lowers the playing score by 9 dB. Voiced mission lines lower it by 7 dB, and loading lowers the menu theme by 8 dB. The results bed plays 8 dB lower during the scorecard fanfare, then returns to its normal level. The master volume setting applies to all cues. Gameplay and support target −29 LUFS and the cinematic beds target −36 LUFS. True peaks are limited to −1 dBTP after gain.

The existing asset importer loads the score as stereo Vorbis streams. After replacing score files, run `python tools/assets/music_gain.py` from this checkout with FFmpeg on PATH then run `--import`. Godot imports the files as looping Vorbis streams; the pause, voice and fanfare lowering lives in `scripts/managers/Global.cs` (the duck table).

## Credits and listening

The final scorecard uses the campaign save gate. The credits show documented game, art, voice, soundtrack, and controller-art attributions. Role labels are in English. The Skip button and the configured cinematic input work with keyboard and controller.

The local [full-track playlist](../.validation/wardline-soundtrack-audition/full-tracks.m3u8) contains all 21 pieces. The [loop-seam playlist](../.validation/wardline-soundtrack-audition/loop-seams.m3u8) contains 20 lossless excerpts across the wrap points. Listening review is pending.

## Verification

These results are from the earlier engine port and have not been repeated in the current project.

All 21 masters have distinct hashes and decode as 48 kHz stereo Vorbis. Gameplay loops run 100.588–110.625 seconds. Supporting loops run 60.000–63.529 seconds, and the credits cue runs 45 seconds. The highest true peak is −10.4 dBTP. The largest measured difference between the last and first decoded samples is 0.00534 of full scale. The source files total 32.61 MiB. old-engine resolved all 21 indexed streams and reported **16,524,544 bytes (15.76 MiB)** of compressed audio. The two pilots also produced nonzero old-engine output through the persistent score player and listener.

The cinematic check exposed stale asset paths in the Mission 2 arrival and aftermath and the Mission 1 epilogue. The stages now reference the shipped structure layers and draw the pose atlases by cell.

After the final import, **14 focused tests passed with zero failures and zero script errors**. The test run was limited to `MusicGainTests` (3), `WardlineScoreTests` (6), `CampaignCreditsTests` (3), `Phase13CutsceneTests.EmbeddedOverlaysBuildAndFinishOnce` (1), and `SoundManagerTests.ShippedTrackAndLineUseMusicAndVoiceBuses` (1). The checks exercised the 21 imports and gain entries, menu continuity and looping, loading attenuation, gameplay input for pause, dialogue attenuation, cinematic seek and skip, Mission 4 results and fanfare, world and operation routing, the final save gate, and both credits exits. The soundtrack code is reflected in the rebuilt workspace graph.
