# Epic Online Services (EOS)

Status (2026-12-25, from the project records): **wired up in GDScript and partly tried against Epic, on one computer only.** No leaderboard, no presence.

- Worked: Device ID login, stats upload, the `first_blood` unlock and progress read-back (2026-12-21); cloud-save upload and read-back, Google and Amazon sign-in (2026-12-23); email sign-in (2026-12-24).
- Not tried: the other 12 unlocks, a second computer (including cloud-save download), the conflict choice, a real in-game account deletion, an exported build.
- Saves are local for guests; signed-in players' saves are also copied to EOS Player Data Storage.

## Pieces

| Piece | Where |
|---|---|
| EOSG plugin 3.1.0 (3ddelano, MIT, GDExtension) | `addons/epic-online-services-godot/`. Its `bin/` is git-ignored (Epic's SDK may not be redistributed); download the plugin's release again after a fresh clone, or the game's scripts that load it will error. Its C# wrappers were deleted. |
| Connection: silent Device ID login, unlock, stat ingest | `scripts/managers/eos_backend.gd` |
| Rules for 13 achievements and 6 stats | `scripts/managers/achievement_rules.gd` |
| Events, local file, queue | `scripts/managers/achievements.gd` (autoload `GameAchievements`; `user://saves/local/achievements.json`). EOS is not started in headless runs. |
| Tests | `tests/test_achievements.gd` (fake backend) |

## Owner setup

1. In the Epic Developer Portal create the achievements `first_blood`, `act_1_clear`, `act_2_clear`, `act_3_clear`, `vanguard_x_down`, `all_bosses`, `squad_complete`, `open_world`, `skyport_open`, `far_cities`, `flawless_mission`, `parry_master`, `mirage_blade_dash`, and the stats `missions_cleared`, `bosses_defeated`, `operatives_unlocked`, `cities_unlocked`, `parries_landed`, `total_playtime_seconds`. Every stat must use **SUM** aggregation (the game sends only increases). Use a **Custom** client policy (the owner's is `GamePlayers`) with only these actions on: Achievements `findAchievementDefinitions`, `findAchievementsForLocalUser`, `readAchievementDefinition`, `unlockAchievementForLocalUser`; Stats `findStats`, `readStat`, `findStatsForLocalUser`, `ingestForLocalUser`. Leave every `...ForAnyUser` action and Connect off. The "GameClient w/ Unlock Achievements" preset lacks the stats ingest action (stat uploads failed with `ClientPolicyMissingAction`). Create achievements as "without stat".
   For online voice (added 2026-12-29) the same client policy also needs Lobbies `connect` and Voice `createLobbyConference`, and nothing else from those two services (owner saved them 2026-12-29).
2. Create `eos_config.cfg` in the project root (git-ignored, and packed into Windows and Android exports by their `include_filter`):

   ```ini
   [eos]
   product_id="..."
   sandbox_id="..."
   deployment_id="..."
   client_id="..."
   client_secret="..."
   ```

   Do **not** type these into Project Settings > `eosg/credentials`: `project.godot` is committed to a public repository. The client secret ships inside the exported game, so the client policy above matters: anyone who extracts the secret can only act as a new device, on its own achievements and stats. If the secret leaks, create a new client in the portal and ship the new secret.

Verified against Epic on 2026-12-21: login, stats upload, `first_blood` unlock, read-back of progress, and all 13 achievement ids match the portal. The other 12 unlocks have not been played through.
3. Run the game in a window and watch the output for `EOS:` and `HAuth` lines.

Achievement icons (locked and unlocked, 512x512) are in `store/eos_achievements/`, named by achievement ID; redraw with `python tools/art/make_eos_icons.py`.

## Notes

- Android: the plugin requires **Use Gradle Build** in the Android export preset and a minimum SDK it states in the export dialog. EOS sends a device identifier to Epic, so declare it in the Play Store data safety form.
- Android (2026-12-26, C# SDK): `addons/eos_android/` replaces the removed add-on's Android code. Build its library with `python -I tools/build_eos_android_plugin.py`, then export with the Android build template installed. The C# side (`__ANDROID__` in the `.csproj`, `EosPlatform`) compiles for Android; device login only, account sign-in is on desktop systems only (Windows, macOS, Linux; tried on Windows). Not done: any export or device test.
- Headless tests while the editor is open: the editor locks the plugin's temporary library copy and a second Godot cannot load the plugin. Close the editor first.
- First blood means the first enemy defeated (Mission 1 has no encounters).

## Google and Amazon sign-in with cloud saves (approved 2026-12-23, proof stage)

Optional sign-in; guests stay local. Saves and settings go to EOS Player Data Storage. The website only signs in, shows the account and takes deletion requests. A small Vercel service holds the secrets.

- `eos_config.cfg` now also needs `encryption_key` (64 hex characters). Keep it for every release.
- The plugin creates an EOS user on a first external login. To keep a guest's achievements, the game must call EOS Connect itself and link the account instead.
- Proof (editor closed, own terminal): `python tools/eos_proof/prove.py storage`, then `google`, then `amazon`.
- 2026-12-23: `storage` failed with `ClientPolicyMissingAction`; `google` and `amazon` not run. After the owner enabled Player Data Storage, `storage` passed (saved and read back).
- `prove.py google` now reads a downloaded Desktop client file (`client_secret*.json`) from Downloads; the one there on 2026-12-23 is a Web client, so a Desktop client is still needed.
- Desktop client created; `google` run: Google sign-in worked, EOS answered `ConnectExternalServiceConfigurationFailure` (check the Google identity provider in the Epic portal).
- Then PASS: EOS accepted the Google token after Google was mapped to the Live sandbox (adding the provider alone is not enough). Amazon and website checks still not run.
- `amazon` also PASSED: Amazon accepted `http://localhost:8765/` and needs no secret with PKCE; EOS answered `InvalidParameters` until a display name (`user_login_info`) was sent. Only the website check is left in step 1. Privacy page `/privacy` named in the Amazon profile does not exist yet.

### Game sign-in (2026-12-23)

Game sign-in built (not committed, not yet tried by the owner): `oauth_sign_in.gd` (browser, PKCE, loopback; no service on Vercel for the game), `eos_account.gd` (link to the guest, move the device to an existing account, sign out), `account_panel.gd`, an Account button in Settings, 10 strings in 17 languages (machine-written, unchecked). `eos_config.cfg` has `[google]` and `[amazon]`. Passed: oauth sign-in, achievements, written localization, system language and menu focus tests; a windowed run showed the panel with EOS connected. The test runner deletes tracked `reports/` folders; restored with `git restore reports/`. Compliance guard: BLOCKED, 2 critical, both flagged in EOS SDK headers; in-app account deletion and a privacy policy are really missing.

Live run through Godot AI with the owner: Google then Amazon sign-in both worked on the same player (`Signed in with: Google, Amazon`), and Google was still signed in after a restart. Sign-out then worked too (back to guest). Fixed: focus was lost after sign-out (not rerun). Not tried: moving a device to an existing account, controller navigation.

- **2026-12-23 cloud saves built (not committed):** `cloud_sync.gd` keeps signed-in players' saves in one EOS Player Data Storage file, `saves.json`; asks when both sides changed; keeps the replaced copy. `test_cloud_sync` (5, fake cloud), `test_achievements` 12, `test_oauth_sign_in` 4, `test_written_localization` 7, `test_menu_session_focus` 3 passed; full suite not run. Live on one computer: the owner signed in, the save (2 campaigns) was uploaded and read back from Epic by a second process, matching. Download to another computer and the conflict choice were not tried live. Choosing works across one file only: no merging. A player who deletes their only campaign is asked which copy to keep. Signing in to a different account on a computer with saves asks too, or uploads them if that account's cloud is empty. 17-language strings are machine-written. Store guard: still BLOCKED (2 critical: account deletion, staging-host string) and no privacy policy. Backup of the real save before testing: `saves.json.before-cloud-test`.

- **2026-12-23 account deletion and privacy page (not committed, website not deployed):** Settings, Account, Delete account deletes the cloud save, signs out to a new guest, optionally erases local saves and achievements, then opens the website support form filled in with the player ID. The player record itself (achievements, stats, Google/Amazon link) can only be deleted by the developer in the Epic portal (Player Search, Data Rights, Delete User; from a web search summary, not verified on Epic's page): the privacy page promises within 30 days. Website: `frontend/public/privacy/index.html`, footer link, prefilled form, FAQ/chatbot answer updated, 16 translations machine-written; search records need re-upload (`chat/upload_search.py`) and `aws/src/faq.json` needs a stack deploy. Retention times on the page come from `aws/template.yaml`; the AWS session had expired, so the deployed stack was not checked. Tests: test_account_deletion 3, cloud_sync 5, achievements 12, local_save_store 7, written_localization 7, menu_session_focus 3; website chat 23, AWS 17, build OK. Confirmation screen viewed and cancelled in game; no real deletion run.

- **2026-12-23 website sign-in built (not committed, not deployed):** in `../wardline_2157_web`: `frontend/api/account.py` (Google/Amazon authorization code with PKCE, signed HttpOnly cookie, no database), `frontend/src/Account.jsx`, privacy page updated, 17 languages (machine-written). Shows the linked game account and player ID, sign-out, deletion request. Hidden until Vercel has `AUTH_SECRET` and a provider's client id/secret; the game account lookup also needs `EOS_WEB_CLIENT_ID`/`SECRET` and `EOS_DEPLOYMENT_ID`. Return address for Google and Amazon: `https://wardline-2157-web.vercel.app/api/account`. The reply shape of Epic's `GET /user/v1/accounts` is unverified (docs would not load) and nothing has been tried against Google, Amazon or Epic. Tests: chat+account 29, AWS 17, build OK; section screenshotted with faked replies. Buttons are plain text, without Google's or Amazon's official button art.
