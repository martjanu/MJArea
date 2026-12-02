<div align="center">

# MJ Arena

**A neon stickman auto-runner with real-time online multiplayer, ranked seasons and procedurally generated tracks.**

![Unity](https://img.shields.io/badge/Unity-6000.3%20LTS-black?logo=unity)
![C#](https://img.shields.io/badge/C%23-.NET-512BD4?logo=csharp)
![Photon Fusion](https://img.shields.io/badge/Netcode-Photon%20Fusion-004480)
![URP](https://img.shields.io/badge/Render-URP%202D-blue)
![Platforms](https://img.shields.io/badge/Platforms-WebGL%20%7C%20Windows-success)

### [▶ Play it in the browser on itch.io](https://martynas1371.itch.io/mj-arena)

<img src="docs/screenshots/gameplay.gif" alt="Gameplay: six runners racing through the Dark Mage Castle, swinging on a chandelier and grabbing mystery boxes" width="720">

<table>
  <tr>
    <td><img src="docs/screenshots/race-neon-gauntlet.png" alt="Six runners jumping a gap on the Neon Gauntlet map"></td>
    <td><img src="docs/screenshots/race-castle.png" alt="A bot match in the Dark Mage Castle"></td>
  </tr>
  <tr>
    <td align="center">Race on <i>Neon Gauntlet</i>, the first map</td>
    <td align="center">Race in the <i>Dark Mage Castle</i></td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/main-menu.png" alt="Main menu"></td>
    <td><img src="docs/screenshots/customize.png" alt="Customize screen with item rarities"></td>
  </tr>
  <tr>
    <td align="center">Main menu</td>
    <td align="center">Cosmetics with rarities</td>
  </tr>
</table>

</div>

**How it's built:** a solo project. I design and build MJ Arena on my own, using
[Claude Code](https://claude.com/claude-code) as a pair programmer (see [AI-assisted development](#ai-assisted-development)).

---

## About

MJ Arena is a 2D mobile-first runner: the stickman runs on its own, **tap to jump, hold to jump higher**.
All players in a room race on the **same seeded track** in real time, dodging hazards, grabbing
mystery boxes and using power-ups against each other. Bots fill empty slots, and a ranked mode with
Elo rating and monthly seasons keeps competitive players coming back.

The whole game is written in C#. Almost all visuals are drawn from code (no sprite sheets), from the
glowing neon lines to the cosmetic outfits.

## Features

### Gameplay
- **Four maps:** *Neon Gauntlet* (2.5 km full track), *Neon Dash* (sprint), *Dark Mage Castle* (multi-floor
  castle with branching paths, a swinging chandelier, pursuing boulders and spirits) and *Sparta* (phalanx
  blocks moving to the music's beat, cavalry chases, arrow volleys).
- **Gadgets and hazards:** jump pads, moving and crumbling platforms, spinners, ice shards, crushers,
  pendulums, mirrors, doors, illusion walls.
- **Mystery boxes** with lightning, freeze, shield, soap, speed boost and a catch-up *loser boost*.
- **Second life**, spectating after a crash and a live track bar with every runner's position.
- **Three modes:** full 2.5 km, 1 km sprint, and **Galaxy Run** (10 km on hoverboards through space):
  switch between two lanes to grab boxes placed at random heights, collect stamina and speed boosts,
  fire your one boost at the right moment; times add up and the last run is a pursuit start ordered by
  total time, signalled by an astronaut's flare. A ghost replays the match's fastest run.

### Multiplayer
- Rooms with join codes, a room browser, **quick play** and **bot matches**.
- **Ranked mode:** rating-based matchmaking with a widening search window, Elo, tiers, monthly
  seasons, season rewards and crowns for last season's top 3.
- Bots with three difficulty levels that read obstacle tells, time jumps and escape chases.

### Progression and social
- XP and levels, coins, chests with published odds, a shop, achievements and stats.
- Cosmetics with rarities: outfits, trails, effects, start-line animations and two full **unique sets**
  (Dark Mage, Spartan) with their own music, sounds and effects.
- **Friends:** online status, requests, invites, joining a friend's room, and chat with a profanity
  filter (EN + LT), report and block.
- Global and ranked **leaderboards**.

### Accounts and platforms
- Play as a guest, or sign in with username and password or Google (Sign in with Apple in progress).
  Progress syncs through cloud save and resolves conflicts between devices.
- In-app purchases (Unity IAP) with an order-id ledger, so a purchase is never granted twice.
- Released for **WebGL** (itch.io) and **Windows**; **Android** and **iOS** releases are being prepared.
  The phone UI respects safe areas.

## Tech stack

| Area | Technology |
|---|---|
| Engine | Unity 6000.3.4f1 (Unity 6.3 LTS), URP 17.3 with the 2D renderer |
| Language | C# |
| Networking | Photon Fusion (Shared mode) |
| Backend services | Unity Gaming Services: Authentication, Cloud Save, Leaderboards, Friends |
| Monetization | Unity IAP 5.5 |
| Input / UI | New Input System, uGUI (built in code) |
| Sign-in | Google (OAuth / Identity Services), Sign in with Apple, Google Play Games |

## Architecture highlights

- **Deterministic procedural generation.** `LevelGenerator` builds every track from a single seed, so
  all players in a room get the same track without sending level data over the network. Speed and
  difficulty depend only on distance. The generator is split into partial classes by concern
  (`Sections`, `Castle`, `Sparta`, `JumpModel`, `Respawn`...).
- **One runner, two brains.** `RunnerController` takes its input through `IRunnerInput`, so the same
  movement code drives both players and `BotBrain` bots.
- **Network versioning.** A `NetVersion` constant keeps incompatible builds out of each other's rooms
  whenever networked state changes.
- **A physics jump model** (`LevelGenerator.JumpModel`) lets the generator check that every gap and
  obstacle can be cleared before it places it.
- **Local-first saves with conflict handling.** PlayerPrefs are the working copy; every change is
  time-stamped and uploaded to Cloud Save in the background, and on start the newer copy wins. When a
  player signs in on a device that has *more* progress (XP, then runs played) than the account's cloud
  copy, the game asks which one to keep instead of silently overwriting either.
- **Purchases are never granted twice.** In-app purchases follow a grant-then-confirm flow: the coins
  and the store's order id go into the wallet's ledger and are saved *before* the purchase is confirmed
  with the store. A re-delivered, unconfirmed order whose id is already in the ledger is confirmed
  without paying out again.
- **Ranked matchmaking with Elo.** Rooms are tagged with a rating bucket; a player joins their own
  bucket or opens a room, and after 20 s alone the search widens by one bucket. Ratings are snapshotted
  at match start and updated with pairwise Elo (K = 40) from the final standings; leaving early counts
  as last place. Tiers come from the player's position on a monthly-reset leaderboard.

## Testing and balancing tools

The `Dev/` folder holds editor-only tools that play the game automatically:

| Tool | What it checks |
|---|---|
| `TestSuite` | Plays every gadget and reports pass/fail |
| `BotSim` | Simulates many bot races and logs distances and causes of death; used to tune bot difficulty |
| `CastleCheck`, `TowerCheck`, `SpiritCheck` | Scenario tests for castle hazards and chases |
| `SpartaWindows` | Sweeps take-off points and jump holds per obstacle and flags timing windows under 150 ms, so no obstacle needs a frame-perfect jump |
| `NetCheck`, `InputCheck`, `BoxCheck` | Networking, input and mystery-box checks |

## AI-assisted development

MJ Arena is built with [Claude Code](https://claude.com/claude-code) as a pair programmer. Game
design, architecture and every decision about what goes in are mine; the AI writes code under
clear rules and is checked by automated tools. The workflow is kept in the repository on purpose:

1. **Spec first.** A feature or map starts as a written plan or spec in [`docs/design/`](docs/design)
   (for example [`SPARTA_MAP_SPEC.md`](docs/design/SPARTA_MAP_SPEC.md)): rules, numbers, edge cases
   and what is out of scope.
2. **Shared project context.** [`CLAUDE.md`](CLAUDE.md) holds the code map, conventions, working rules
   and a dated log of decisions, so every session continues from where the last one stopped.
3. **Implement in small steps**, each with a clear commit message.
4. **Verify automatically.** The play tests and simulations in `Dev/` (see above) check every change:
   gadget tests, bot race simulations and timing-window sweeps, not just "it compiles".
5. **Play-test and iterate.** Feedback rounds are written down ([`docs/feedback/`](docs/feedback))
   and turned into the next plan.

## Project structure

```
MJArea/
├── MJ Arena/                  Unity project
│   └── Assets/
│       ├── Scripts/           Game code (namespace MJArena)
│       │   ├── Network/       Rooms, matches, ranked, spectating (Photon Fusion)
│       │   ├── UI/            Menus, HUD, neon UI widgets
│       │   ├── Dev/           Automated play tests and simulations (editor only)
│       │   └── Editor/        Build settings scripts
│       ├── Scenes/            Multiplayer.unity (the only scene)
│       ├── Prefabs/           NetPlayer, MatchState
│       └── Resources/         Audio, fonts
├── docs/
│   ├── design/                Feature and map plans and specs, written before implementation
│   ├── prompts/               Design prompts for new maps and cosmetic sets
│   ├── feedback/              Play-test feedback rounds
│   ├── release/               Store release checklists (Google Play, App Store)
│   └── legal/                 Privacy policy, terms of service
├── CLAUDE.md                  Project context and working rules for the AI coding assistant
└── BACKLOG.md                 Roadmap and known issues
```

## Getting started

### Just play it

**[Play MJ Arena on itch.io](https://martynas1371.itch.io/mj-arena)**: in the browser (WebGL) or as a
Windows download.
No Unity needed.

### Run the project in Unity

1. Install **Unity 6000.3.4f1** through Unity Hub. Add **WebGL Build Support** and/or
   **Windows Build Support (IL2CPP)**, and **Android** / **iOS Build Support** if you build for phones.
2. Clone the repository and open the `MJ Arena` folder (not the repository root) in Unity Hub.
   The first import takes a few minutes.
3. Open `Assets/Scenes/Multiplayer.unity` (the only scene) and press **Play**.
4. **PRACTICE** and **BOT MATCH** work offline right away. Online modes, accounts, friends,
   leaderboards and the shop need the services below.

### Connect the online services (for your own copy)

The repository contains the IDs of the original project, so a fresh clone talks to the original
servers. For your own copy, replace them with your own:

1. **Photon Fusion (multiplayer).** Create a *Fusion* app at
   [dashboard.photonengine.com](https://dashboard.photonengine.com) and paste its App ID into
   **App Id Fusion** in `Assets/Photon/Fusion/Resources/PhotonAppSettings.asset`.
   The free plan allows 20 players online at once, and the free launch plan allows 100.
2. **Unity Gaming Services.** In Unity: *Edit → Project Settings → Services*, link the project to your
   own Unity Cloud project. Then, in the [Unity Dashboard](https://cloud.unity.com):
   - **Authentication:** turn on *Username & Password* (and *Google* if you use Google sign-in);
   - **Cloud Save** and **Friends:** turn them on, no extra setup needed;
   - **Leaderboards:** create two boards with exactly these IDs:

     | ID | Sort | Score kept | Reset |
     |---|---|---|---|
     | `total_xp` | highest first | best | never |
     | `ranked_rating` | highest first | latest | monthly, on the 1st at 00:00 UTC, scores archived |

3. **Google sign-in (optional).** In Google Cloud Console, create an OAuth client of type
   *Web application*:
   - add your WebGL host as an authorised JavaScript origin (for itch.io: `https://html-classic.itch.zone`);
   - add `http://localhost:53682/` as a redirect URI (used by the Windows build and the editor);
   - put the client ID into `GoogleSignIn.ClientId` (`Assets/Scripts/GoogleSignIn.cs`) and add it to the
     Google provider in Unity Authentication.
4. **In-app purchases (optional).** The editor uses Unity IAP's fake store, so the shop can be tested
   without a store account. Real purchases need the consumable products `com.mjgames.mjarena.coins500`,
   `coins1500` and `coins5000` created in Google Play Console / App Store Connect.

### Build

*File → Build Profiles*, pick **Web** or **Windows**, then **Build**. Builds go to `MJ Arena/Builds/`
(ignored by git). For phones, follow the step-by-step checklists in
[`docs/release/PLAY_RELEASE.md`](docs/release/PLAY_RELEASE.md) and
[`docs/release/APPLE_RELEASE.md`](docs/release/APPLE_RELEASE.md).

## Roadmap

### Milestones so far

| Date | Milestone |
|---|---|
| 2026-10-03 | First prototype: neon runner, seeded track generator, bots, online rooms |
| 2026-10-27 | Full 2.5 km track, 1 km sprint mode and mystery boxes on the home straight |
| 2026-11-01 | Customization: outfits, trails and effect styles, and two secret unique sets |
| 2026-11-02 | Accounts with cloud save and Google sign-in, XP and levels, stats, leaderboard |
| 2026-11-03 | *Dark Mage Castle*: a 2.5 km multi-floor map with branching paths and chases |
| 2026-11-05 | Economy, shop, achievements, friends and ranked seasons |
| 2026-11-08 | *Sparta* map with music-synced obstacles (practice mode) |
| 2026-11-14 | Friend chat, in-app purchases, Google Play and App Store release prep |
| 2026-12-01 | Sprint ghosts, ICE STORM, chest reel, Galaxy Run: 10 km hoverboard mode with a pursuit start |

### In progress: mobile launch 📱

The game already runs on WebGL and Windows. Now it is heading to phones:

- [ ] **Google Play:** Android build (IL2CPP, ARM64, AAB), the closed test that Google requires
      (12 testers for 14 days), store listing and Data safety form
- [ ] **App Store:** Sign in with Apple, Xcode build, TestFlight beta, App Review
- [ ] **Coin packs for real money** on both stores: the code is ready (Unity IAP, an order-id ledger so a
      purchase is never granted twice); the store products are still to be created
- [ ] **Google Play Games sign-in** on Android
- [ ] Photon **launch plan** (100 players online at once) and testing on real low-end phones

### Next up

- [ ] **Sparta map online:** bring it from practice to bot matches and online rooms, with bot
      difficulty tuning
- [ ] **"Servers are full" screen:** when the player limit is reached, show a neon popup with
      *Try again*, *Practice* and *Bot match* instead of a plain connection error
- [ ] **Anti-cheat for ranked:** check ranked results on the server (Unity Cloud Code) instead of
      trusting the client
- [ ] **Friends and chat** tested end to end with real accounts on several devices

### Later

- [ ] More maps and unique sets. New ones start from the design prompts in [`docs/prompts/`](docs/prompts).

The full list, with decisions and details, is in [BACKLOG.md](BACKLOG.md).

## Author

Made by [@martjanu](https://github.com/martjanu).
