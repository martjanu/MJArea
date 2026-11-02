# MJ Arena – backlog

Work planned for later, roughly in the order it makes sense to do it. Added 2026-11-01, status updated 2026-11-02.

**Open:** 1 Sync, 2 XP, 3 Skin unlock, 4 Skin rarity, 6 Public server.
**Done:** 5 Stats, 7 in-game settings, 8 Spartan / Dark Mage (to test in Unity), 9 room animation, 10 style options; both bugs (host double sound, second life + orb).

## 1. Sync (optional account + cloud save) – itch.io only (decided 2026-11-02)
The game ships on **itch.io only** (WebGL + Windows), no app stores, so no Google Play / Apple accounts.
- **Play without an account (guest):** everything works; progress is saved only locally (PlayerPrefs / the browser)
  and can be lost (cleared browser data, another device). Say so once, gently (e.g. on the Settings screen).
- **Log in (optional):** Unity Gaming Services **Authentication with username + password** + **Cloud Save**:
  progress follows the player to any browser / PC.
- Guest → creating an account: the guest's local progress is uploaded into the new account (nothing lost).
- Logging into an existing account on a device with guest progress: the account's cloud save wins (ask first if
  the guest progress is bigger, e.g. "Keep this device's progress / Load account progress").
- Save: nickname, outfit + effect styles + unlocked secret sets (`Cosmetics.Mine`, Dark Mage / Spartan flags),
  practice bests, and later XP / unlocks / stats. Conflicts between devices: newest save wins.
- Settings: "SIGN UP / LOG IN" (username + password), "LOG OUT"; show who is logged in.
- Setup outside the code: Unity Dashboard project (Authentication with username/password + Cloud Save), a short
  privacy policy (can live on the itch.io page).
- Cost: Authentication free; Cloud Save free up to 1M writes + 1M reads + 5 GiB a month.
- Not now: itch.io-account login (possible but much more work); Google/Apple sign-in only if the game ever goes to stores.

## 2. XP system
- XP for runs (distance, place, wins), bot matches and online matches; levels with an XP bar.
- Decide: how much XP per action, level curve, what a level-up gives (skins, see 3).
- Show: results card (+XP), level on the main menu and the room's player cards.

## 3. Skin unlock
- Today every style is free. Lock some behind levels / achievements (e.g. "win 10 online runs").
- Customize screen: locked styles shown with a lock and how to get them.
- Bots keep random styles (locks don't apply to them).

## 4. Skin rarity
- Rarity tiers (e.g. Common / Rare / Epic / Legendary) with a colour on the style name and maybe a glow.
- Ties in with unlocks (rarer = harder to get).

## 5. Statistics tracking - DONE 2026-11-02
- Per player: runs, wins, podiums, best distance, best sprint time, km run, boxes opened, lightning hits, soap slips...
- A STATS screen; feeds XP and unlock goals; saved with Sync.
- Done: `PlayerStats` (one JSON blob in PlayerPrefs `MJArena.Stats`, ready for Cloud Save), counted in `Network/MultiplayerGame.Stats.cs` (local runner only) + soap hits in `Soap.cs`; STATS button top-right of the main menu (`UI/MenuController.Stats.cs`: RACES / RECORDS / BOXES); "+1 WIN" / "NEW BEST ..." line on the results card. Still open: send the blob with Sync (item 1), XP / unlocks read it (items 2-3).

## 6. Public server
- To be defined: quick play into public rooms (join a game without a code), always-on public rooms, and/or our own dedicated server.
- Note: Photon Fusion is free up to 100 concurrent online players (launch plan); 500 CCU is $125/month.
- Before release: a version check so old and new builds never meet in one room ("Update required").

## 7. Settings during a game - DONE 2026-11-02
- Open Settings (sound, music, etc.) from the match / practice HUD without leaving the run.

## 8. New outfits: Spartan and Dark Mage - DONE 2026-11-02 (as secret sets)
- Two full themed outfits across the CHARACTER slots (helmet with crest, chest armour, sandals, shield-arm look / dark hood, robe, glowing hands, purple trail...).
- Decided: secret sets unlocked by a code in the nickname field (Dark Mage `XS777`, Spartan `aemilius_termopilis`), a one-click SET button, a style in every slot, own music / sounds when the full set is worn (`DARK_MAGE_PLAN.md`, `SPARTAN_PLAN.md`, `UNIQUE_SETS_PLAN.md`).
- Still to check: the latest unique-set work (Spartan spec v2, host GO priority) was written with the editor closed - compile and test it in Unity. Further polish: `FEEDBACK_2026-11-02.md`.

## 9. Room: waiting animation - DONE 2026-11-02
- The stickmen on the room's player cards move while waiting (idle bob, wave, stretch, dance when READY).

## 10. Style options for more things - DONE 2026-11-02 (OBSTACLES tab, own screen only)
- **Box styles:** how the mystery boxes look.
- **GO styles:** the start countdown / GO.
- **Obstacle styles:** themes for spikes, saws, platforms...
- Decide: a player choice (Customize) or a track theme everyone sees the same.

## 11. Leaderboard (levels of all accounts)
Needs 1 (Sync / accounts) and 2 (XP) first. Plan: XP_PLAN.md for the XP itself.
- Unity Gaming Services **Leaderboards** (works with the Authentication + Cloud Save from item 1): submit the
  player's total XP whenever it changes; the server ranks everyone.
- Screen: top 50-100 (place, nickname, level) + your own place ("You: #1 284 of 9 870").
- Defaults chosen in planning (the developer may change them): only **logged-in** players are listed (guests aren't,
  a reason to make an account); all-time total XP; no server-side anti-cheat at first (add Cloud Code validation,
  e.g. a cap on XP per match, if cheaters show up).
- Check the Leaderboards free tier on Unity's pricing page before building.

## Bugs
- ~~**Double sound when hosting:**~~ fixed 2026-11-02 (the host's own bots played their crash twice).
- ~~**Second life + jump orb:**~~ closed 2026-11-02 (jump on an orb, fall, revived by SECOND LIFE, then couldn't jump). Not reproducible with the current code (orb chain, ceiling-spike orb and pink orb all jump fine after the revive); most likely fixed earlier by ignoring triggers queued before a revive. Reopen if it shows up again.
