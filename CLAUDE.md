# MJ Arena — instructions for Claude Code

**MJ Arena** is a 2D neon auto-runner (a stickman runs on its own; tap = jump, hold = higher jump)
with online multiplayer, made in Unity for phones (landscape, UI built for 844×390), WebGL and Windows.

The Unity project is in `MJ Arena/` (one level below the repo root). Open it in Unity 6.3 LTS (6000.3.4f1).

## Tech
- Unity 6000.3.4f1, URP 17.3 (2D renderer), new Input System (`Assets/InputSystem_Actions.inputactions`), uGUI.
- Multiplayer: **Photon Fusion** (`Assets/Photon/`, do not edit those vendor files).
- Unity MCP package: `com.coplaydev.unity-mcp`. Several Unity projects live on this PC (e.g. MJ3D / Ashvale).
  If you use the Unity MCP, make sure the active instance is **MJ Arena** (`Application.productName == "MJ Arena"`).

## Code map (`MJ Arena/Assets/Scripts`, namespace `MJArena`)
- `RunnerController`: the auto-running stickman: jump, coyote time, jump buffer, gadget reactions, death. Input comes from `IRunnerInput` (player or bot).
- `LevelGenerator`: builds the track from a seed (same seed = same track for every player). Speed and difficulty depend only on distance.
- Gadgets and hazards: `Gadgets`, `JumpPad`, `MovingPlatform`, `CrumblePlatform`, `Spinner`, `Hazard`, `IceShards`, `MysteryBox`, `EffectBadge`.
- Look and feel: `NeonDraw`, `StickmanVisual`, `CameraFollow`, `AudioManager` (clips in `Resources/Audio`), fonts in `Resources/Fonts` (OFL).
- `BotBrain`: bot runners.
- `Network/` (`MJArena.Net`): `MultiplayerGame` (rooms: create, join with a code, browse; runs matches), `NetPlayer`, `MatchState`, `BotMatch`.
- `UI/`: `MenuController` (all menus, split into `MenuController.*.cs`), `NeonUI` (colours, building blocks; `NeonUI.Widgets.cs`: scroll lists, steppers, headers, countdown, name tags), `SafeAreaFitter`. `MobileSetup` sets the phone orientation.
- `Dev/` (editor only): `TestSuite` (automated play test of every gadget: in Play mode call `TestSuite.Begin()`, then read `TestSuite.Report` when `TestSuite.Done`), `TestPilot`, `BotSim`, `BoxCheck`, `InputCheck`, `NetCheck`.

Scene: `Assets/Scenes/Multiplayer.unity` (the only scene; practice is the solo mode).
Prefabs: `NetPlayer`, `MatchState`. Builds go to `MJ Arena/Builds/` (git-ignored).

## Working rules
- The user writes Lithuanian or English. Ask questions with the clickable multiple-choice tool (AskUserQuestion).
- The user commits with GitHub Desktop: don't `git push` yourself. When a piece of work is done, suggest a commit summary.
- After changes: check that the scripts compile, and run `TestSuite` for anything that touches the runner, the track or the gadgets.
- Keep new code in `Assets/Scripts`, in the `MJArena` namespace.

## Backlog
Planned work and known bugs live in `BACKLOG.md` (open: skin unlocks, rarity, public server; done items are marked there).

## Notes / status
Add short dated notes here when something important is decided or finished, so the next session knows.
- 2026-11-02: The lightning shock takes the caster's LIGHTNING style (new networked `NetPlayer.ShockId`: new builds); also fixed the shock arcs being drawn a metre wide (a glowing blob).
- 2026-11-02: Online/bot match: ghosts drawn where players really are (no 3 m offset); start line by points (sprint: one spot; full track 1 m apart, most points at the back, ties seed-random), bots set off with everyone. SPEED BOOST and LOSER BOOST are one box (LOSER BOOST: 5+ runners 75 % of rivals ahead, 4 or fewer only the last; +200 % / rivals per runner ahead). Main-menu runner hidden until a game starts. TestSuite 28/28 (before the LOSER BOOST change).
- 2026-11-02: Leaderboard (backlog 11) done: `Leaderboard.cs` + TOP 100 screen (`UI/MenuController.Leaderboard.cs`), UGS board id `total_xp` (Dashboard), package com.unity.services.leaderboards 2.3.4; only logged-in players with XP are listed, no anti-cheat yet. Test entries in the board can be wiped with Dashboard → Leaderboards → Total XP → Reset Leaderboard.
- 2026-11-02: Sync (backlog 1) done: `CloudSync` (self-booting, UGS project b1d973c8… linked; guests never call the network), save = `CloudSync.SaveData` under Cloud Save key "save"; add new synced progress to `SaveData`/`Snapshot`/`Apply`. Optional username/password or Google (`GoogleSignIn`, Web OAuth client, Windows redirect `http://localhost:53682/`, WebGL jslib). Packages: com.unity.services.authentication 3.8.1, cloudsave 3.4.2. Claude can't create accounts or type passwords: the developer tests sign-in themselves.
- 2026-11-02: XP (backlog 2) as in `XP_PLAN.md` (bot match: same formula, no extra ×0.5 - developer confirmed). `PlayerStats.xpQuarters` (+ `dailyWinDay`) in the Stats blob; `PlayerLevel` (level maths, `Format`, `WithLevel`), `XpAward` (last award for the results card); awarded in `Network/MultiplayerGame.Xp.cs` from the same place/match hooks as the stats (`PlayerStats.Counting` respected); UI in `UI/MenuController.Xp.cs` (results card bottom-left strip, main-menu LEVEL badge). `NetPlayer.Level` is a new [Networked] field: new builds. Bots show no level.
- 2026-11-02: Statistics (backlog 5). `PlayerStats` (namespace `MJArena`) = the local player's lifetime counters as one serialisable class, JSON in PlayerPrefs `MJArena.Stats` (add fields freely; renaming loses values). Counted in `Network/MultiplayerGame.Stats.cs` from `MultiplayerGame.runner` only (never bots / ghosts): a run starts when your runner sets off and ends when it stops (crash, finish, freeze, reset/leave); best distance only on the full track, best sprint = CrossTime - start on any 1 km sprint run; places / matches at the RunResults / MatchOver phase change (BotMatch, MatchState.RunPlaces / Winner), only against rivals. Soap hits in `Soap.TryStep` / `Soap.Remove` (online the rival's RPC_SoapUsed). `PlayerStats.Counting = false` in the Dev tests' Begin(). STATS screen: `UI/MenuController.Stats.cs`, button top-right of the main menu; `PlayerStats.LastRunNote` on the results card. Later the same day: `totalPoints` (your run points, bot match + online, at RunResults) and `playSeconds` (game time from setting off to the run end, every mode; shown "12 h 34 min").
- 2026-10-26: code cleanup. Run placing moved to `Network/RunRanking` (shared by MatchState and BotMatch; the old `1e9 - time` float lost precision and tied different finishers). LevelGenerator placement checks use each piece's build-time x (`Piece.x`), never live positions of moving saws/platforms, so all players get the same track. `RunClock` is restarted only by the local player's runner. Bloom lives in `NeonPostFx`. The old prototype (`GameManager`, `Prototype.unity`) is deleted. BoxCheck "second life: back before the spikes" fails on the old code too (respawn ~17–20 m back vs the test's 16 m limit).
- 2026-10-26: LevelGenerator, MultiplayerGame, MenuController and RunnerController (box effects) are now partial classes split into topic files (`<Class>.<Topic>.cs`); no logic changed. TestSuite 28/28, BoxCheck 14/15 (the known second-life distance check).
- 2026-11-02: FEEDBACK_2026-11-02.md built: READY / DOORS / DOUBLE JUMP / SECOND LIFE rows (Look = two longs, new networked LookCode2, AirJumpId, ReviveId: new builds), Customize showcase + gallery, Dark Mage polish, unique host finish sounds. TestSuite 27/27. Boost sounds wait for approval. Sync / XP / leaderboard (BACKLOG 1, 2, 11; XP_PLAN.md) only when the developer asks.
- 2026-11-02: unique sets final (Dark Mage decisions + Spartan spec v2): full-set trigger, frog / sled slips, own music + sounds for both (developer approved them), host GO priority, DM whirl shield + GO flames, Spartan phalanx + THIS-IS-SPARTA countdown + Persian fog. Compiled and tested afterwards.
- 2026-11-02: UNIQUE_SETS_PLAN.md built (own slips on unique soaps, unique room waiting, Dark Mage trail grows with speed, host GO priority online); fixed the GO flash / GO bursts never showing. Not yet compiled in Unity at the time of writing.
- 2026-11-02: Spartan secret set (code `aemilius_termopilis`), see `MJ Arena/CLAUDE.md`. Secret codes now go in the nickname field and never become the name (Dark Mage's XS777 too).
- 2026-11-02: Backlog 7 (in-game settings + pause), 9 (moving room stickmen), 10 (OBSTACLES tab: boxes / GO / obstacle theme, own screen only) done; Dark Mage secret set (code XS777) with particle effects; double crash sound for the host's bots fixed. The "second life + orb, can't jump" bug could not be reproduced with the current code (three orb scenarios tested). Planned next: Spartan set (`SPARTAN_PLAN.md`).
- 2026-11-01: Customization: main menu CUSTOMIZE with a running preview; CHARACTER tab (hair/hat, top, pants, gloves, shoes, trail) and EFFECTS tab (shield shape, lightning, soap, freeze, teleport). Outfits are drawn in code (`Cosmetics`, `OutfitShapes`, `EffectSkins`, `StickmanOutfit`, `UIStickman`), sent as `NetPlayer.LookCode` (new networked field - new builds), shown on the room cards; bots get random styles.
- 2026-10-29: Finish places: the exact crossing moment between frames (`RunnerController.CrossTime`, online `NetPlayer.FinishTime` - new [Networked] field), crossings share a place only within 0.02 s (was 0.15 s and frame-time based, so packs of bots tied). Shields stack up to 3 (one bubble each, every hit takes one); `NetPlayer.ShieldOn` became `ShieldLayers` - new builds.
- 2026-10-29: LOSER BOOST counts runners, not metres: it switches on only if 75 % of your rivals in the race are ahead when you open the box (then it lasts the full time), +20 % per runner ahead (running or finished, not crashed), recounted live, 20 s. SPEED BOOST ×1.6 on the straight (sprint), ×1.2 on the obstacle part. LIGHTNING only strikes among the leading 80 % of runners still running.
- 2026-10-28: SPEED BOOST is ×1.5 everywhere (30 s on the obstacle part, 15 s on the straight). LOSER BOOST gives +20 % per full 75 m behind the current leader and is re-measured every physics step, so it shrinks as you catch up.
- 2026-10-28: SHIELD is its own layer (kept when you open other boxes; `NetPlayer.ShieldOn` is a new networked field - new builds). Lightning no longer removes the victim's effect; its 4 m slow stacks (-20 % per strike) and ignores shields. Soap lands 40-80 m ahead. Ice shards vanish after 2 s.
- 2026-10-27: Straight boxes (sprint, last 500 m, tie-break): LIGHTNING (3 rivals, 1 s stun, effect gone, 4 m splash slow), LOSER BOOST, PINK SOAP (thrown 50 m ahead), SPEED BOOST ×1.5/15 s, FREEZE 3 s; FOG/SECOND LIFE/DOUBLE JUMP only on the obstacle part. New: `BoxEffect` values, `NetPlayer.StunId`, three RPCs - new builds needed. Sprint bot matches have no difficulty levels.
- 2026-10-27: Track now 2.5 km (straight from 2 km); new SPRINT 1 KM mode (rooms, bot match, practice); tie-break run is a 1 km sprint for everyone; bots chase SPEED BOOST on the straight; host plays bots-only runs x3. Fixes: second life never respawns inside the previous gadget section (speed pad + gap), triggers queued before a teleport/revive are ignored (gravity gate flipped you after a revive), shield bubble cleared on death, ghosts no longer freeze mid-air, spectating is smooth. `MatchState.TrackMode` is a new [Networked] field: new builds needed.
- 2026-10-26: UI cleanup. Shared widgets live in `NeonUI.Widgets.cs`; button click sounds are a parameter (`Sfx.Back` for back/leave), not guessed from names; the match HUD and both results cards (online + bot match) share one `ShowStandings` path and only rebuild texts when values change.
