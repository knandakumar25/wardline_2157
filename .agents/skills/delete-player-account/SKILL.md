---
name: delete-player-account
description: Carry out Wardline 2157 account deletion requests, doing every step an agent can and guiding the owner only through the rest. Use when the owner asks to handle, check or delete account requests, when a deletion request email arrives, or when asked how account deletion works.
---

# Delete a player's account

A player chooses **Delete account** on the website's Account page or in the game. That only sends a request, which must be carried out **within 30 days**.

Copies are in `.claude/skills/` and `.agents/skills/` of both the game and website repositories; change all four together.

## How to behave

- Do every step yourself that you can. Do not ask permission to look things up, and do not hand the owner a step you can do.
- Ask **once** per run, just before deleting: deletion is permanent. One yes covers every account and action named in that question.
- Stop for the owner only where listed under "Only the owner can".
- Never type the owner's passwords or codes, never read secret values, and do not write players' details into files you keep, notes or commit messages.

## Steps

1. **Find the requests** (no questions). Get the admin function's name, invoke it, read the reply, then delete the reply file. Use the AWS MCP server or the CLI:

   ```bash
   fn=$(aws cloudformation describe-stack-resource --stack-name wardline-support --region us-east-1 --logical-resource-id AdminFunction --query StackResourceDetail.PhysicalResourceId --output text)
   aws lambda invoke --function-name "$fn" --region us-east-1 --cli-binary-format raw-in-base64-out --payload '{"owner":"list"}' reply.json
   ```

   Each request has `id`, `email`, `provider`, `username`, `account`, `playerId`, `at` (seconds) and `epicDone`. If there are none, say so and stop. Run it from a temporary folder.
2. **Find each player in Epic.** If you can drive a browser and the owner is signed in at https://dev.epicgames.com/portal, open **Player Search**, search the `playerId` (or the `account` ID if none), and check the linked account matches `account`. The player ID comes from the player's own game or browser: **if it does not match, do not delete anything**; report it.
3. **Ask the owner once.** List each account (email, sign-in method, days left of the 30, what Epic shows) and say it will be permanently deleted in Epic and on the site. Include in the same question whether to email the player afterwards, if you have access to the support mailbox.
4. **Delete in Epic:** **Delete Product Data** or **Delete User** for that player.
5. **Delete on the site** (same function). Send `epicDone` only after step 4 succeeded, or when no player ID is given and Epic found nothing:

   ```bash
   aws lambda invoke --function-name "$fn" --region us-east-1 --cli-binary-format raw-in-base64-out --payload '{"owner":"delete","id":"<id>","epicDone":true}' reply.json
   ```

   Success is `{"deleted": true, "requests": n, "phoneByHand": ""}`. An `error` means nothing more was deleted; it is safe to run again.
6. **Check** by listing again: the request should be gone. Delete `reply.json`.
7. **Tidy up.** If agreed, email the player that the account is deleted and remove their emails from the support mailbox. Without mailbox access, write the message for the owner to send.
8. **Report** what was deleted and anything left for the owner.

## Only the owner can

Guide them one step at a time, then carry on yourself.

- **Sign in to AWS** if it has expired: ask them to run `! aws login`.
- **Sign in to the Epic Developer Portal** (password and any code). If you cannot drive a browser, guide them through steps 2 and 4 and have them tell you what the linked account is.
- **Delete a phone record by hand** when `phoneByHand` is not empty: Firebase console, project `axiom-force`, Authentication.
- **Send or delete email** if you have no access to the support mailbox.

## What is removed

The website account record and username, their support requests and uploaded files, their Firebase phone record (numbers confirmed by text) and, through step 4, their Epic data. Database backups expire after 35 days and server logs after 30. Saves on the player's own computer stay.

## Unusual cases

- **They only email:** ask them to use **Delete account**; a request cannot be made for them.
- **They cannot sign in:** have the owner confirm who they are, then delete their records by hand (accounts table items, support requests, Epic, Firebase).
- **Google did not delete the phone record:** try again; if it keeps failing, check the service account `wardline-account-eraser` and the secret `wardline-support/firebase-admin`.
- **Old game builds** delete the cloud save at once and open a support request instead.

Without an agent, the owner does the same on the website: sign in as admin, **Deletion requests**, tick **Done in Epic**, **Delete**.
