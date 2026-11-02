# DARK MAGE CASTLE 2.5 km – plan (decided with the developer 2026-11-02)

A second **FULL 2.5 KM** map next to NEON GAUNTLET: add it to the FULL mode's maps (`Maps.cs` / `EntryMap`), so the
CHOOSE A MAP window shows it for FULL 2.5 KM. Online the host's map goes with the room as today (`MatchState.MapId`).

## Look
- **Same castle look as the DARK MAGE CASTLE sprint**: brick floor, ceiling with brick courses, torches, Gothic windows,
  banners, columns, chandeliers, Dark Mage music (a host's full unique set overrides it, as on the sprint map).
- **Not one flat height** like the sprint map: the castle is much **taller**, with several floors (halls stacked on top
  of each other, stairs / ledges between them). Every floor has its own brick floor + ceiling. Decoration never blocks
  the running / jumping space.
- The camera follows the runner up and down between floors (smoothly, no jumps on a floor change).

## Track layout
- 0 – 2000 m: the castle obstacle part (below). **2000 – 2500 m: the flat straight** as on every full track
  (straight boxes as today), on one floor, ending at a castle-themed finish.
- Built from the track seed like NEON GAUNTLET: same seed = same castle, same branches, same "sometimes" traps for every
  player. Speed and difficulty still depend only on distance (x). Use build-time x (`Piece.x`) for all placement checks.
- **All obstacles on this map are new castle obstacles** (no reused NEON GAUNTLET gadgets in the obstacle part).

## Branching paths
**A special feature of this map only.** Future maps must not follow this idea: keep the branching / multi-floor code
specific to DARK MAGE CASTLE 2.5 km (not a general map rule or a default in `LevelGenerator`).
- **3–4 branches over the 2 km** (roughly every ~500 m), each ~100–200 m long, then the paths **merge** again.
- Usually **two** paths (upper + lower), **sometimes three** (upper, middle, lower).
- The paths are **equal**: about the same length and difficulty, they only have **different obstacles**.
- **Getting up to a higher path**: only through gadgets – **chandeliers**, **mirrors** (blue mirror moves you to the
  other path) and **platforms** (moving / crumbling ledges, the crumbling stone bridge). Not by a plain jump from the
  ground.
- **Falling off a higher path:**
  - sometimes you just **drop to the floor below** and keep running on that path (only time lost);
  - sometimes there is a **chasm with spikes** at the bottom: falling in = death (same rules as any hazard: shield /
    second life work as usual). Such chasms can be **crossed by chandeliers**.
- **Mystery boxes on every path equally** (same distances on each path, so no path is a "box path").
- **Other players (ghosts):** drawn where they really are, on their real floor. Because the castle is tall, a rival on
  another floor may be off-screen – that's fine ("sometimes you see them, sometimes not").
- Bots must pick a path (seed + bot randomness) and handle every castle obstacle; the TestSuite / BotSim should cover
  the castle too.

## Castle obstacles
- **Magic book** lying on the floor: stepping on it = stun, you turn into a **frog** for a moment (reuse the Dark Mage
  frog slip look). Jump over it.
- **Chandelier on a rope** hanging from the wall/ceiling: jump onto it, **tap again to jump off** like the jump rings /
  orbs (it swings). Main way up to a higher path and over spike chasms. Missing the tap: you drop (to the floor below,
  or into a chasm if there is one).
- **Crumbling stone bridge** over a chasm: stones fall away shortly after you step on them – keep running.
- **Bat swarm** flying at head height: jumping too early hits them; time the jump (or stay low).
- **Secret bookshelf door**: a torch lever on the wall; hit it (jump into it) and the bookshelf swings open into a
  **shortcut**; miss it and you take the normal way.
- **Magic mirror (blue)**: running into it moves you to the **other path** (up or down).
- **Rolling barrels / cannonballs** coming the opposite way along the floor: jump over them.

### Rules decided
- Hitting **bats** or a **barrel / cannonball** = **death** (like any hazard; shield / second life work as usual).
- **Frog** from the magic book lasts **1.5 s** (standing still as a frog, then running on).
- **Difficulty ramps like NEON GAUNTLET**: easy and sparse at the start, denser and faster towards 2 km; spike chasms
  only from ~500 m.
- The **tie-break sprint** of a castle 2.5 km match runs on **DARK MAGE CASTLE sprint** (not NEON DASH).

## "Sometimes traps" (seed-based, the same for everyone in that run, with a fair tell)
- **Illusion wall**: some walls are illusions you run straight through, real ones must be jumped.
  Tell: illusion walls **shimmer**.
- **Two doors** at a fork: one is a shortcut, the other a longer loop with obstacles; which is which changes per run.
  Tell: a **torch burns above the right door**.
- **Mirror lottery**: the mirror sends you **20 m forward** or **10 m back**. Tell: the mirror glows **green**
  (forward) or **red** (back).
- These can appear **anywhere** in the obstacle part (on branches and on the shared track).

## Notes for the builder
- Biggest change: `LevelGenerator` must support several floors / parallel paths that split and merge, deterministic
  from the seed, with the runner's distance still measured along x (placing, LOSER BOOST, start line, results keep
  working). Keep NEON GAUNTLET and the sprint maps unchanged.
- Teleports (mirrors, mirror lottery) must go through the existing teleport / revive path so queued triggers are
  ignored (as for the gravity gate fix) and online ghosts follow.
- Any new networked state (e.g. frog stun from the book if it isn't local-only) means new builds – say so.
- After building: compile, run TestSuite (+ castle cases), a few bot matches on the castle map.
