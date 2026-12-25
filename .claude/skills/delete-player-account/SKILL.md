---
name: delete-player-account
description: The owner's steps for carrying out a Wardline 2157 player's account deletion request. Use when a player asks to have their account or data deleted, when a deletion request email arrives, or when asked how account deletion works.
---

# Delete a player's account

A player chooses **Delete account** on the website's Account page or in the game (Settings, then Account). That only sends a request. The owner carries it out **within 30 days** (the privacy page promises this).

This copy exists in both the game and website repositories; change both together.

## Rules for agents

- The owner does the deleting. Walk them through the steps; do not sign in as admin, press Delete or delete records yourself.
- Deleting cannot be undone. Do not write players' details into the repository, notes or commit messages.

## Steps

1. **Read the email** at the support address. It says who asked.
2. **Open the list.** Sign in as admin on https://wardline-2157-web.vercel.app/account (username, password, then the emailed code) and choose **Deletion requests**. If the player should be told afterwards, copy their email address now: the request disappears once it is done.
3. **Delete them in Epic.** There is no server API for this. In https://dev.epicgames.com/portal open **Player Search**, search the player ID shown (or the account ID if none is shown), check that the linked account matches the account ID, then choose **Delete Product Data** or **Delete User**. The player ID comes from the player's own game or browser, so never skip the check.
4. **Delete them on the site.** Back on **Deletion requests**, tick **Done in Epic**, press **Delete**, then **Delete everything**. If no player ID is shown and Epic finds nothing, tick the box and carry on.
5. **Tidy up.** If the page names a phone number to delete by hand, remove it in the Firebase console (project `axiom-force`, Authentication). Email the player if wanted, then remove their emails from the inbox.

## What Delete removes

- The website account record and username.
- Their support requests and uploaded files.
- Their Firebase phone sign-in record (only numbers confirmed by text).

Left to expire: database backups (35 days) and server logs (30 days). Saves on the player's own computer stay.

## Unusual cases

- **They only email:** ask them to use **Delete account**; the admin page cannot create a request.
- **They cannot sign in:** confirm who they are, then delete their records by hand (accounts table items, support requests, Epic, Firebase).
- **They changed their mind:** they cancel on the website's Account page, and the request leaves the list.
- **The page says Google did not delete the phone record:** nothing was deleted. Try again; if it keeps failing, check the service account `wardline-account-eraser` and the secret `wardline-support/firebase-admin`.
- **Old game builds** still delete the cloud save at once and open a support request.

Code: `aws/src/deletion.py`, `aws/src/support_admin.py` and `frontend/src/AdminDeletions.jsx` in the website repository; `scripts/ui/account_panel.gd` in the game repository.
