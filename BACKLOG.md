# MJ Arena – backlog

Work planned for later, roughly in the order it makes sense to do it. Added 2026-11-01, status updated 2026-11-02.

**Open:** 3 Skin unlock, 4 Skin rarity, 6 Public server, 12 Friends.
**Done:** 1 Sync, 2 XP, 5 Stats, 7 in-game settings, 8 Spartan / Dark Mage, 9 room animation, 10 style options, 11 Leaderboard; both bugs (host double sound, second life + orb).
**Left to do outside the code:** a short privacy policy on the itch.io page; publish the Google sign-in app (Audience) so everyone can use it; try Google sign-in in the itch.io WebGL build.

## 1. Sync (optional account + cloud save) – itch.io only (decided 2026-11-02) - DONE 2026-11-02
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
- Not now: itch.io-account login (possible but much more work); Apple sign-in only if the game ever goes to stores.
- Done: `CloudSync.cs` (UGS Authentication 3.8.1 + Cloud Save 3.4.2; one Cloud Save key "save" = `CloudSync.SaveData` JSON:
  nickname, Look codes, Dark Mage / Spartan unlocks, practice bests, the whole `PlayerStats` incl. XP). PlayerPrefs stay the
  working copy: a change is noticed within 3 s (stamped `MJArena.SaveTime`) and uploaded ~15 s later while logged in; a
  cached session signs back in at start and the newer copy wins; a new account gets the device's progress; logging into an
  account with less progress than the device asks "KEEP THIS DEVICE'S / LOAD ACCOUNT'S". Settings: ACCOUNT card (guest note /
  LOGGED IN AS / LOG OUT) and the ACCOUNT screen (`UI/MenuController.Account.cs`: username + password, SIGN UP / LOG IN,
  SIGN IN WITH GOOGLE). Google (added at the developer's request): `GoogleSignIn.cs` + `Plugins/WebGL/GoogleSignIn.jslib`,
  one "Web application" OAuth client (`GoogleSignIn.ClientId`); Windows/editor via the browser + `http://localhost:53682/`,
  WebGL via the Google Identity Services button over the game (JavaScript origins incl. https://html-classic.itch.zone).
  Tested in the editor: sign up, cached re-login, auto upload, apply, Google sign-in. WebGL build with UGS succeeds; Google
  in the itch.io build still to try there. Still open: a short privacy policy on the itch.io page; publish the Google app
  (Audience) so not only test users can sign in.

## 2. XP system - DONE 2026-11-02
- XP for runs (distance, place, wins), bot matches and online matches; levels with an XP bar.
- Decide: how much XP per action, level curve, what a level-up gives (skins, see 3).
- Show: results card (+XP), level on the main menu and the room's player cards.
- Done as decided in `XP_PLAN.md`: XP only from online rooms and bot matches (W = humans + bots × 0.25, XP = W × your run
  points / the winner's, match win +10 online / +5 bot match, first won match of the day ×2), levels with no cap.
  Kept in `PlayerStats.xpQuarters` (quarters, part of the Stats blob); maths in `PlayerLevel.cs`, awards in
  `Network/MultiplayerGame.Xp.cs`, screens in `UI/MenuController.Xp.cs` (results card "+X XP" + bar + LEVEL UP in its
  bottom-left corner, main-menu LEVEL badge + bar), level on room cards and name tags (`NetPlayer.Level`, new networked
  field - new builds), STATS shows level + total XP. Level-ups give nothing yet (skins: item 3).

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
- Done: `PlayerStats` (one JSON blob in PlayerPrefs `MJArena.Stats`, ready for Cloud Save), counted in `Network/MultiplayerGame.Stats.cs` (local runner only) + soap hits in `Soap.cs`; STATS button top-right of the main menu (`UI/MenuController.Stats.cs`: RACES / RECORDS / BOXES); "+1 WIN" / "NEW BEST ..." line on the results card. The blob is synced by item 1 and holds the XP of item 2; skin unlocks (item 3) can read it later.

## 6. Public server
- To be defined: quick play into public rooms (join a game without a code), always-on public rooms, and/or our own dedicated server.
- Note: Photon Fusion is free up to 100 concurrent online players (launch plan); 500 CCU is $125/month.
- Before release: a version check so old and new builds never meet in one room ("Update required").

## 7. Settings during a game - DONE 2026-11-02
- Open Settings (sound, music, etc.) from the match / practice HUD without leaving the run.

## 8. New outfits: Spartan and Dark Mage - DONE 2026-11-02 (as secret sets)
- Two full themed outfits across the CHARACTER slots (helmet with crest, chest armour, sandals, shield-arm look / dark hood, robe, glowing hands, purple trail...).
- Decided: secret sets unlocked by a code in the nickname field (Dark Mage `XS777`, Spartan `aemilius_termopilis`), a one-click SET button, a style in every slot, own music / sounds when the full set is worn (`DARK_MAGE_PLAN.md`, `SPARTAN_PLAN.md`, `UNIQUE_SETS_PLAN.md`).
- The latest unique-set work (Spartan spec v2, host GO priority) has since been compiled and tested; the polish from `FEEDBACK_2026-11-02.md` is built too.

## 9. Room: waiting animation - DONE 2026-11-02
- The stickmen on the room's player cards move while waiting (idle bob, wave, stretch, dance when READY).

## 10. Style options for more things - DONE 2026-11-02 (OBSTACLES tab, own screen only)
- **Box styles:** how the mystery boxes look.
- **GO styles:** the start countdown / GO.
- **Obstacle styles:** themes for spikes, saws, platforms...
- Decide: a player choice (Customize) or a track theme everyone sees the same.

## 11. Leaderboard (levels of all accounts) - DONE 2026-11-02
Needs 1 (Sync / accounts) and 2 (XP) first. Plan: XP_PLAN.md for the XP itself.
- Unity Gaming Services **Leaderboards** (works with the Authentication + Cloud Save from item 1): submit the
  player's total XP whenever it changes; the server ranks everyone.
- Screen: top 50-100 (place, nickname, level) + your own place ("You: #1 284 of 9 870").
- Defaults chosen in planning (the developer may change them): only **logged-in** players are listed (guests aren't,
  a reason to make an account); all-time total XP; no server-side anti-cheat at first (add Cloud Code validation,
  e.g. a cap on XP per match, if cheaters show up).
- Check the Leaderboards free tier on Unity's pricing page before building.
- Done: pricing page (2026-11-02): Leaderboards "Free for a limited time". `Leaderboard.cs` (com.unity.services.leaderboards
  2.3.4, board `total_xp` created in the Dashboard: highest to lowest, keep best, no buckets/tiers/reset): logged-in players
  with XP > 0 send their total XP (+ nickname as metadata) after each cloud sync / login; guests can look (signed in
  anonymously, never listed). TOP 100 button on the main menu → `UI/MenuController.Leaderboard.cs` (place, player, level,
  total XP, top 3 yellow, you cyan; "YOU #1 of 1 · LV 1 · 0.8 XP" under the list, guests get a LOG IN button). Tested in
  the editor with the developer's Google account.

## 12. Friends (list, online status, invite)
Needs accounts from item 1 (logged-in players only; guests are asked to log in).
- **Friends list** screen (from the main menu): your friends with their nickname, level and whether they are **online**
  (and, when known, what they are doing: in the menu / in a room / racing).
- **Friend requests:** after a run, on the final results table, a small "add friend" icon next to every other human
  player (not bots, not players already your friends, not you). Incoming requests show on the friends screen
  (ACCEPT / DECLINE); remove a friend from the list.
- **Invite a friend:** from the friends list, invite an online friend into your room; they get a popup
  ("X invites you to a room" JOIN / NO) that joins with the room code.
- Likely tech: Unity Gaming Services **Friends** (com.unity.services.friends: requests, friend list, presence,
  messages for the invite) on top of the Authentication from item 1; online players need to know each other's UGS
  player id (e.g. a new networked field on `NetPlayer`, so the results table can send the request: new builds).
- Check the Friends free tier / pricing on Unity's pricing page before building.

## Bugs
- ~~**Double sound when hosting:**~~ fixed 2026-11-02 (the host's own bots played their crash twice).
- ~~**Second life + jump orb:**~~ closed 2026-11-02 (jump on an orb, fall, revived by SECOND LIFE, then couldn't jump). Not reproducible with the current code (orb chain, ceiling-spike orb and pink orb all jump fine after the revive); most likely fixed earlier by ignoring triggers queued before a revive. Reopen if it shows up again.
