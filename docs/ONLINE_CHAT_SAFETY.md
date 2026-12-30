# Online chat safety

This is not legal advice or a compliance certificate. The rules below come from secondary summaries found on 2026-12-29; **the official texts were not read**. A lawyer must confirm them before any release.

## What the game does (step 1: quick and typed messages)

- Online play is in debug builds only, so no player has this chat yet.
- Any chat, quick messages included, needs both players to have chat on and to have given a birth year that makes them surely 18 or older (owner, 2026-12-29). The age question does not say what unlocks, and is asked once. The answer is self-declared and easy to lie about. The year stays in `user://chat.cfg`; the server learns only whether chat is allowed.
- The server checks typed text (`scripts/net/ChatRules.cs`): English only, abuse, threats, sexual words, contact and personal details. Three refusals turn that player's chat off until they rejoin. The check misses things and can be evaded.
- At most 5 messages in 10 seconds. Nothing is stored or logged. The connection is not encrypted.
- Mute hides the partner's messages here. Block stops all messages while the blocker stays. A block does not carry to another game: players have no lasting identity yet.
- Report opens the website's support page. No transcript exists to attach.

## Rules and where they stand

| Rule | What was reported | Where the game stands |
|---|---|---|
| Brazil, ECA Digital (in force 2026-03-17) | Games may not let children interact with other players without parental consent | Under-18 and unknown players get no chat. **Open:** whether a self-declared age is enough, and whether co-op play itself counts as interaction |
| US, COPPA amendments (compliance from 2026-04-22) | Parental consent for children's personal information; voice may count | Chat stores nothing. Existing sign-in asks personal details with no age check: **open** |
| US state laws (for example Louisiana) | Protections for under-18s in games with chat | **Not checked** state by state |
| EU, GDPR Article 8 and Digital Services Act | Parental consent ages up to 16 | **Not checked** |
| EU KIDS Act | Proposal only, not law | Watch |
| UK, Online Safety Act and Children's Code | Children's Code covers services children are likely to use | **Not checked** |
| India, DPDP Rules | Parental consent under 18 from 2027-05-14 | **Open** |
| Australia, Children's Online Privacy Code | Draft, expected by December 2026 | **Final status not checked** |

## Also open before release

- Privacy policy: say that chat passes through the game server and is not kept.
- Store rules and age ratings for games where players talk.
- Who reads reports, and how fast.

## Checking age (searched 2026-12-29, not confirmed in official documents)

- The game asks for a birth year. No API or outside service is used.
- Summaries say Brazil does not accept self-declared age for some content. Whether player chat is covered is **open**.
- Apple (Declared Age Range) and Google Play (Age Signals) offer age signals for mobile apps. Nothing was found for Steam, Epic or itch.io.
- A paid verification service would handle ID or face data and needs the owner's approval.

## Voice (built 2026-12-29, debug builds only)

- Off until the player turns it on in the chat menu. Only for players who say they are 18 or older. The server opens a room only when both players have chat and voice on and neither has blocked the other.
- Push-to-talk (V or the on-screen button), clips up to 8 seconds. The clip is transcribed on the speaker's computer (Vosk, English) and checked with the chat rules; only a passing clip is sent, through Epic. Unclear speech is refused. Three refusals turn voice off for that game.
- Limits: the age is self-declared; the check runs on the player's computer, so a modified game can skip it; speech in other languages may be heard as harmless English and pass; tested only with two computer voices; desktop only.
- Do not release voice publicly before there is a real age check (recommendation of 2026-12-29).
- Not tried: a second player joining the room (needs a second sign-in), a real microphone, hearing the sound, exports, macOS and Linux.
- Privacy policy and store disclosures do not mention voice yet: **open**.
