# MJ Arena – backlog

Work planned for later, roughly in the order it makes sense to do it. Added 2026-11-01, status updated 2026-11-02.

**Open:** nothing big. (14: real-money coin packs still need a payment provider; 15: Cloud Code checks of ranked results later.)
**Done:** 1 Sync, 2 XP, 5 Stats, 7 in-game settings, 8 Spartan / Dark Mage, 9 room animation, 10 style options, 11 Leaderboard, 13 DARK MAGE CASTLE 2.5 km; both bugs (host double sound, second life + orb).
**Outside the code - DONE 2026-11-02 (developer):** privacy policy on the itch.io page; Google sign-in app published (Audience); Google sign-in tried in the itch.io WebGL build.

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
  Tested in the editor: sign up, cached re-login, auto upload, apply, Google sign-in. WebGL build with UGS succeeds.
  Done by the developer (2026-11-02): Google sign-in tried in the itch.io build, privacy policy on the itch.io page,
  Google app published (Audience) so everyone can sign in.

## 2. XP system - DONE 2026-11-02
- XP for runs (distance, place, wins), bot matches and online matches; levels with an XP bar.
- Decide: how much XP per action, level curve, what a level-up gives (skins, see 3).
- Show: results card (+XP), level on the main menu and the room's player cards.
- Done as decided in `docs/design/XP_PLAN.md`: XP only from online rooms and bot matches (W = humans + bots × 0.25, XP = W × your run
  points / the winner's, match win +10 online / +5 bot match, first won match of the day ×2), levels with no cap.
  Kept in `PlayerStats.xpQuarters` (quarters, part of the Stats blob); maths in `PlayerLevel.cs`, awards in
  `Network/MultiplayerGame.Xp.cs`, screens in `UI/MenuController.Xp.cs` (results card "+X XP" + bar + LEVEL UP in its
  bottom-left corner, main-menu LEVEL badge + bar), level on room cards and name tags (`NetPlayer.Level`, new networked
  field - new builds), STATS shows level + total XP. Level-ups give nothing yet (skins: item 3).

## 3. Skin unlock - DONE 2026-11-05 (with 14: buy in CUSTOMIZE, CHEST, starters free)
- Today every style is free. Lock some behind levels / achievements (e.g. "win 10 online runs").
- Customize screen: locked styles shown with a lock and how to get them.
- Bots keep random styles (locks don't apply to them).
- **Decided 2026-11-05:** styles unlock through **achievements**, the **shop** (coins) and **reward boxes** (item 14),
  not through levels. Free from the start: **one style per CHARACTER slot** (plus NONE); EFFECTS and OBSTACLES start
  with only their **default**.
- **Achievements (decided 2026-11-05):** wins (win 1 / 10 / 50 / 100 online runs), distance (run 10 / 100 / 1000 km in
  all), boxes and effects (open 100 boxes, strike 50 rivals with lightning, make 20 players slip on your soap).
  Each gives coins and some give a style. Still to decide: the exact steps and which style each one gives.

## 4. Skin rarity - DONE 2026-11-05 (tiers shown in Customize; locks / shop / boxes use them later)
- Rarity tiers (e.g. Common / Rare / Epic / Legendary) with a colour on the style name and maybe a glow.
- Ties in with unlocks (rarer = harder to get).
- **Decided 2026-11-05:** five tiers plus a sixth for the secret sets: COMMON, RARE, EPIC, LEGENDARY, MYTHIC and
  **UNIQUE** (Dark Mage / Spartan - code-only, never in boxes or the shop).
- **Colours:** COMMON grey, RARE blue, EPIC violet, LEGENDARY gold, MYTHIC pink (magenta); UNIQUE glows and changes
  colour every 2 s, fading smoothly through 7 colours.
- **Which style is which tier:** by how fancy it is - plain ones (CAP, T-SHIRT, JEANS...) COMMON, more interesting
  RARE / EPIC, the showiest (CROWN, CAPE, RAINBOW trail, ATOM shield...) LEGENDARY / MYTHIC, a similar mix in every
  slot. The building session proposes the full list, the developer approves it.

## 5. Statistics tracking - DONE 2026-11-02
- Per player: runs, wins, podiums, best distance, best sprint time, km run, boxes opened, lightning hits, soap slips...
- A STATS screen; feeds XP and unlock goals; saved with Sync.
- Done: `PlayerStats` (one JSON blob in PlayerPrefs `MJArena.Stats`, ready for Cloud Save), counted in `Network/MultiplayerGame.Stats.cs` (local runner only) + soap hits in `Soap.cs`; STATS button top-right of the main menu (`UI/MenuController.Stats.cs`: RACES / RECORDS / BOXES); "+1 WIN" / "NEW BEST ..." line on the results card. The blob is synced by item 1 and holds the XP of item 2; skin unlocks (item 3) can read it later.

## 6. Public server - DONE 2026-11-05 (QUICK PLAY + version check)
- **Decided 2026-11-05: QUICK PLAY.** A button drops you into a free public room; if there is none it makes one and
  waits for others (no own server). It starts once **at least 2 humans** are in: then it waits **30 s** more and
  fills the empty seats with bots.
- Note: Photon Fusion is free up to 100 concurrent online players (launch plan); 500 CCU is $125/month.
- Before release: a version check so old and new builds never meet in one room ("Update required").

## 7. Settings during a game - DONE 2026-11-02
- Open Settings (sound, music, etc.) from the match / practice HUD without leaving the run.

## 8. New outfits: Spartan and Dark Mage - DONE 2026-11-02 (as secret sets)
- Two full themed outfits across the CHARACTER slots (helmet with crest, chest armour, sandals, shield-arm look / dark hood, robe, glowing hands, purple trail...).
- Decided: secret sets unlocked by a code in the nickname field (Dark Mage `XS777`, Spartan `aemilius_termopilis`), a one-click SET button, a style in every slot, own music / sounds when the full set is worn (`docs/design/DARK_MAGE_PLAN.md`, `docs/design/SPARTAN_PLAN.md`, `docs/design/UNIQUE_SETS_PLAN.md`).
- The latest unique-set work (Spartan spec v2, host GO priority) has since been compiled and tested; the polish from `docs/feedback/FEEDBACK_2026-11-02.md` is built too.

## 9. Room: waiting animation - DONE 2026-11-02
- The stickmen on the room's player cards move while waiting (idle bob, wave, stretch, dance when READY).

## 10. Style options for more things - DONE 2026-11-02 (OBSTACLES tab, own screen only)
- **Box styles:** how the mystery boxes look.
- **GO styles:** the start countdown / GO.
- **Obstacle styles:** themes for spikes, saws, platforms...
- Decide: a player choice (Customize) or a track theme everyone sees the same.

## 11. Leaderboard (levels of all accounts) - DONE 2026-11-02
Needs 1 (Sync / accounts) and 2 (XP) first. Plan: docs/design/XP_PLAN.md for the XP itself.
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

## 12. Friends (list, online status, invite) - DONE 2026-11-05 (UGS Friends; not yet tested with two accounts)
Needs accounts from item 1 (logged-in players only; guests are asked to log in).
- **Friends list** screen (from the main menu): your friends with their nickname, level and whether they are **online**
  (and, when known, what they are doing: in the menu / in a room / racing).
- **Friend requests:** after a run, on the final results table, a small "add friend" icon next to every other human
  player (not bots, not players already your friends, not you). Incoming requests show on the friends screen
  (ACCEPT / DECLINE); remove a friend from the list.
- **Invite a friend:** from the friends list, invite an online friend into your room; they get a popup
  ("X invites you to a room" JOIN / NO) that joins with the room code.
- **Join a friend (decided 2026-11-05, both ways):** a JOIN button next to a friend who is in a room takes you there.
- Likely tech: Unity Gaming Services **Friends** (com.unity.services.friends: requests, friend list, presence,
  messages for the invite) on top of the Authentication from item 1; online players need to know each other's UGS
  player id (e.g. a new networked field on `NetPlayer`, so the results table can send the request: new builds).
- Check the Friends free tier / pricing on Unity's pricing page before building.

## 13. DARK MAGE CASTLE 2.5 km map - DONE 2026-11-03
The full spec is `docs/design/CASTLE_2500_PLAN.md` (repo root, incl. "Rules decided"). Floors / branching paths are for this map
only: the code lives in its own files, not as LevelGenerator defaults.
- Wiring (2026-11-02): `Maps.CastleFull` (= 1, the same id as the castle sprint, so a castle match's tie-break sprint runs
  in the castle), `Maps.FullChoice` (PlayerPrefs `MJArena.FullMap`), `Maps.Choice(sprint)`; `MatchState.MapFor` returns
  `MapId` for every run kind (new builds). Now in `Maps.FullNames` and the picker (`EntrySprint` / `EntryMap`, icon
  `UIMapIcon.CastleTall`: three floors and a swinging chandelier).
- Track (`LevelGenerator.Castle.cs`, used only when `Maps.CastleFullActive`): floors 7 m apart (`CastleLaneGap`; floor 0 =
  "Ground" pieces, so teleport / second life / boxes' safe spots use it; floors 1-2 = "CastleFloor" stone slabs with a
  `CastleSlab` marker - bumping a slab's side is not a crash, you drop). Shared stretches of 80-120 m and 3-4 branches
  (130-190 m, sometimes three floors): an UP chandelier under an opening takes you up (the slab starts where its throw
  lands, worked out with the same swing / throw maths as the runner: `PlanUp`), blue mirrors switch floors, holes drop
  you, the upper slab ends over a clear landing. Boxes at the same x on every floor (planned first, small obstacles keep
  out, a gadget that takes the spot drops it). 2000-2500 m: the normal straight, castle finish gate with towers.
  Each floor's touching pieces are merged before building (a collider seam could bump a runner off the ground).
- Gadgets (`CastleGadgets.cs`, runner side `RunnerController.Castle.cs`): chandelier = real pendulum (`Chandelier.Step`),
  grabbed by a jump, a tap throws you (UP 20 m/s to the floor above, ACROSS a normal jump over a spike chasm), no tap in
  1.5 s = drop; magic book (frog 1.5 s, `StunKind.Cursed` with a duration, "CURSED!" toast, not counted as a soap slip);
  crumbling stone bridge (`CrumblePlatform` stones); bats at head height (hazard; jump only after them); bookshelf +
  torch lever (`CastleLever`, a `TrackSwitch`); mirrors (`CastleMirror`: blue = other floor, green +20 m, red -10 m, once
  per runner, low enough to jump); two doors (low one to run in or jump, tall one unavoidable; the torch door skips the
  stretch); rolling barrels / cannonballs (`CastleBarrel`, RunClock timing; a ball appearing right in front of a runner
  passes through them); illusion walls shimmer (sometimes under bats: trust them). Spike pits / troughs only from 500 m.
  All teleports go through `PlaceAt` (queued triggers ignored). No new networked fields (the frog already travels as
  `StunId`); ghosts are drawn where they really are, `LevelGenerator.GhostFloorAt` finds the floor they stand on.
- Bots: `BotHint` height bands (`bandLo/Hi`, checked when pressing) and choices (`group` / `option`, `LevelGenerator.Choices`:
  equal paths picked at random, tells read right 60 / 85 / 95 % Easy / Normal / Hard); they time chandelier throws with the
  runner's own maths (`ThinkHanging`) and hop barrels as they come. Castle obstacles forgive a slightly-off jump more than
  NEON GAUNTLET's, so bots slip up more there: `BotBrain.CastleFactor` 5 (Easy `CastleEasyFactor` 3.5).
- Tests: `Dev/CastleCheck` (21 gadget cases, right and wrong way); TestSuite on NEON GAUNTLET; BotSim on the castle
  (perfect bots finish; Normal mean ~770 m, Easy winner mean ~635 m; NEON GAUNTLET baseline Normal mean ~650 m).

## 14. Coins, reward boxes and a shop (added 2026-11-04) - DONE 2026-11-05 except real-money payment (packs show "not available yet")
Builds on 2 (XP / levels), 3 (skin unlock) and 4 (rarity); saved with 1 (Sync).
- **Coins (in-game currency):** earned by playing - per run (place / distance), match wins, first win of the day,
  level-ups; maybe small amounts in practice. Shown on the main menu and the results card ("+25 coins").
  No real money for now (itch.io); if real-money purchases ever come, that is a separate decision.
- **Decided 2026-11-05:** coins for the **place in a run**, a **match win**, each **new level** and **achievements**.
  **Buy coins for real money in the shop:** build the code and the UI now (coin packs, a BUY button, a "purchase
  complete" flow) but the actual payment does **not** work yet - it is connected later, once the store / payment
  provider is chosen (itch.io has no in-game purchases; e.g. Stripe / Xsolla, or a store's own billing).
  **3 coin packs**, e.g. 500 / 1500 / 5000 coins for 0.99 / 2.99 / 7.99 EUR (prices to confirm).
- **Amounts (decided 2026-11-05, small numbers, to tune):** 1st place in a run ~10 coins (less for lower places),
  match win +25, new level +50; reward box ~150; styles from ~100 (COMMON) to ~1500 (LEGENDARY).
- **Reward box** (not the race's mystery box - needs its own name, e.g. "CRATE" / "CHEST"): opened for a random
  cosmetic, the odds by rarity (item 4). Two ways to get one: buy it with coins, or get one free at each level-up.
  An opening animation; a duplicate turns into coins instead. Show the odds in the game (fair, and the law in some
  countries asks for it).
- **Shop** screen (main menu): buy reward boxes and chosen styles directly with coins; maybe a few styles that rotate
  daily. Locked styles from item 3 can point to the shop ("BUY 500" next to the lock).
- **Saving / cheating:** coins and owned styles go into the Cloud Save blob (item 1); local saves can be edited by a
  player, so if coins ever matter (leaderboard, trading) move the balance server-side (Unity Gaming Services
  Economy / Cloud Code - check their free tier first).
- **To decide before building:** coin amounts per action and box / style prices; how many box tiers; which styles
  are shop-only, box-only or level rewards; whether the secret sets (Dark Mage / Spartan) ever appear in boxes
  (probably never: they stay code-only); bots unaffected.

## 15. Ranked mode (added 2026-11-04) - DONE 2026-11-05
- **Built:** RANKED button (MULTIPLAYER), rating matchmaking with widening, auto-start, pairwise Elo, tiers by board
  percent with divisions, monthly seasons (chests for the peak tier + soft reset), "ranked_rating" board (RANKED tab
  on TOP 100); then the extras: top-3 crowns (from the board's archived version, drawn after the name on room cards,
  name tags, results and the MULTIPLAYER menu), CHAMPION trail (gold, through the UNIQUE colours, little crowns),
  "S1 GOLD" season badge + tier on room cards, EPIC+ chests for PLATINUM 1 / DIAMOND 2 / NEON 3 of the season chests,
  season dates on screen ("SEASON 1 · 1 NOV - 30 NOV · 25 DAYS LEFT"; seasons = calendar months, UTC).
  **Later:** Cloud Code checks of results.
Needs 1 (accounts) and the matchmaking part of 6 (public server / quick play); ranked list next to the TOP 100 (11).
- **RANKED button** (main menu): joins a queue and is matched with players of a similar rank - no room codes,
  no hand-made rooms. Logged-in players only.
- **Fixed rules** so every ranked match is the same kind: set number of runs, map / mode chosen by the game
  (e.g. a rotation), no host settings.
- **Decided 2026-11-05:** **2-8 players** per match (starts at 2, waits a while for more), **no bots ever**, seasons of
  **1 month** (changed from 3 months the same day).
- **Rating** after each match from your place against everyone in it (a multi-player rating, e.g. Elo counted
  pairwise or a TrueSkill-like system): beating higher-rated players gives more, losing to lower ones costs more.
- **Tiers** shown as a badge: e.g. BRONZE / SILVER / GOLD / PLATINUM / DIAMOND / NEON (with divisions), on the main
  menu, room / match cards and name tags (a new networked field: new builds).
- **Seasons:** rating resets softly every season (e.g. a month); end-of-season rewards (a badge / style, ties in
  with 3 and 14).
- **Season rewards (decided 2026-11-05):** when a season ends, every player gets a reward for the **highest tier
  they reached** that season (higher tier = better reward), and the **top 3 of the ranked leaderboard** get an extra
  reward on top.
  - For the tier reached: **reward boxes** (more / rarer for a higher tier) and a **season badge** (e.g. "S1 GOLD")
    next to the name, seen by everyone.
  - **Top 3:** a gold / silver / bronze **crown** next to the name for the whole next season (only the crown).
  - **Season champion (1st place):** wears the **CHAMPION trail** for the whole next season; it passes to the new
    champion every month (one player at a time has it).
- Tiers: BRONZE, SILVER, GOLD, PLATINUM, DIAMOND, NEON, each with 3 divisions (e.g. GOLD II). Season start: a soft
  reset - everyone drops about one tier.
- **Tier thresholds by percentage** of ranked players (always fair, however many play): NEON top 1 %, DIAMOND top 5 %,
  PLATINUM top 15 %, GOLD top 35 %, SILVER top 65 %, the rest BRONZE (numbers to tune).
- **Boxes for the tier reached:** BRONZE 1, SILVER 2, GOLD 3, PLATINUM 4, DIAMOND 5, NEON 6 (the higher tiers with at
  least an EPIC guaranteed).
- **CHAMPION trail:** a gold chain of little glowing crowns with sparks, fading through the UNIQUE colours.
- **Ranked leaderboard:** a separate UGS leaderboard of ratings (top players + your place).
- **Fairness:** leaving mid-match counts as last place; bots never in ranked (or only to fill an empty seat, with no
  rating change - to decide); the race runs on each player's machine (Photon Shared mode), so results can be faked
  by a modified client - if ranked matters, check results server-side (Cloud Code) or accept the risk at first.
- **Decided 2026-11-05 (later):** 3 runs, mode + map random per match (like QUICK PLAY); queue starts at +-150
  rating and widens by 150 every 20 s, with 2+ players it waits up to 30 s more for others (max 8); ratings are
  counted on each client and sent to a UGS leaderboard "ranked_rating" (monthly reset) - risk of faked results
  accepted for now (Cloud Code checks later).
- **To decide before building:** players per match (min / max), how long to wait in the queue before widening the
  rank range, which maps / modes, tier names and thresholds, season length and rewards.

## 16. Practice: best TIME instead of best score (added 2026-11-04, changed 2026-11-05) - DONE 2026-11-05
- **Decided 2026-11-05:** practice keeps a **best time** instead of a best score (distance), in **both** modes:
  the 1 km sprint and the 2.5 km full track. Only a **finished** run counts (time from the start to the finish line,
  `RunnerController.CrossTime`); a crash sets no record. Until you have finished once: "NO TIME YET".
- Where: `MultiplayerGame.Offline.cs` (`PracticeNewBest`, `MJArena.PracticeSprintBest`, the full-track best),
  the practice end card (`MenuController.Practice.cs`: "NEW BEST TIME"), the progress strip's yellow best mark
  (`MenuController.TrackBar.cs` - now where your best-time ghost would be, or drop it), STATS records
  (`PlayerStats`), and the Cloud Save blob (`CloudSync.SaveData`).

## 17. "Servers are full" message (added 2026-11-14)
- **Why:** the Photon plan caps how many players can be online at once (free launch plan: 100 CCU). When it is
  reached, a new player who tries any online mode (QUICK PLAY, RANKED, CREATE, JOIN, the room list) can't connect;
  today they only get a generic "couldn't connect" error. Solo modes (PRACTICE, BOT MATCH) and everything on Unity
  Services (account, friends, chat, TOP 100, shop) keep working.
- **What:** recognise Photon's "max CCU reached" answer (Fusion `ShutdownReason` / `StartGameResult` for a full
  app, as opposed to no internet) and show a **good-looking neon popup** instead of the plain error, e.g.:
  - title **SERVERS ARE FULL** (with a small animated touch - pulsing glow or a stickman waiting in a queue);
  - "Lots of runners online right now. Try again in a minute.";
  - buttons **TRY AGAIN** (retries the same action), **PLAY PRACTICE** and **BOT MATCH** (start solo right away),
    and CLOSE;
  - optionally an automatic retry countdown ("trying again in 20 s").
- Where: `Network/MultiplayerGame.Rooms.cs` / `QuickPlay` / `Ranked` (the connect results), `UI/MenuController`
  (the popup, built with `NeonUI`). Check it on phone size too.

## Bugs
- ~~**Double sound when hosting:**~~ fixed 2026-11-02 (the host's own bots played their crash twice).
- ~~**Second life + jump orb:**~~ closed 2026-11-02 (jump on an orb, fall, revived by SECOND LIFE, then couldn't jump). Not reproducible with the current code (orb chain, ceiling-spike orb and pink orb all jump fine after the revive); most likely fixed earlier by ignoring triggers queued before a revive. Reopen if it shows up again.
