<div align="center">

# MJ Arena

**A neon stickman auto-runner with real-time online multiplayer, ranked seasons and procedurally generated tracks.**

![Unity](https://img.shields.io/badge/Unity-6000.3%20LTS-black?logo=unity)
![C#](https://img.shields.io/badge/C%23-.NET-512BD4?logo=csharp)
![Photon Fusion](https://img.shields.io/badge/Netcode-Photon%20Fusion-004480)
![URP](https://img.shields.io/badge/Render-URP%202D-blue)
![Platforms](https://img.shields.io/badge/Platforms-WebGL%20%7C%20Windows-success)

</div>

<!--
  TODO: add a gameplay GIF or 2-3 screenshots here, e.g.
  ![Gameplay](docs/gameplay.gif)
-->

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
- **Local-first saves.** PlayerPrefs are the working copy; changes are stamped, uploaded to Cloud Save
  in the background, and the newer copy wins on the next sign-in.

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

1. Install **Unity 6000.3.4f1** through Unity Hub (add WebGL / Android / iOS build support as needed).
2. Clone the repository and open the `MJ Arena` folder in Unity Hub.
3. Open `Assets/Scenes/Multiplayer.unity` and press **Play**. Practice mode works offline.
4. For online play and accounts:
   - set your own **Photon Fusion App ID** in the Photon settings;
   - link the project to your own **Unity Gaming Services** project (Authentication, Cloud Save,
     Leaderboards, Friends).

## Roadmap

See [BACKLOG.md](BACKLOG.md). Next up: the Sparta map in online modes, server-side checks of ranked
results, and store releases on Google Play and the App Store.

## Author

Made by [@martjanu](https://github.com/martjanu).
