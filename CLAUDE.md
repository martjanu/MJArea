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
- `GameManager`: the single-player prototype loop (best distance in PlayerPrefs `MJArena.BestDistance`).
- `BotBrain`: bot runners.
- `Network/` (`MJArena.Net`): `MultiplayerGame` (rooms: create, join with a code, browse; runs matches), `NetPlayer`, `MatchState`, `BotMatch`.
- `UI/`: `MenuController` (all menus), `NeonUI`, `SafeAreaFitter`. `MobileSetup` sets the phone orientation.
- `Dev/` (editor only): `TestSuite` (automated play test of every gadget: in Play mode call `TestSuite.Begin()`, then read `TestSuite.Report` when `TestSuite.Done`), `TestPilot`, `BotSim`, `BoxCheck`, `InputCheck`, `NetCheck`.

Scenes: `Assets/Scenes/Multiplayer.unity` (the game), `Assets/Scenes/Prototype.unity` (the single-player prototype).
Prefabs: `NetPlayer`, `MatchState`. Builds go to `MJ Arena/Builds/` (git-ignored).

## Working rules
- The user writes Lithuanian or English. Ask questions with the clickable multiple-choice tool (AskUserQuestion).
- The user commits with GitHub Desktop: don't `git push` yourself. When a piece of work is done, suggest a commit summary.
- After changes: check that the scripts compile, and run `TestSuite` for anything that touches the runner, the track or the gadgets.
- Keep new code in `Assets/Scripts`, in the `MJArena` namespace.

## Notes / status
Add short dated notes here when something important is decided or finished, so the next session knows.
