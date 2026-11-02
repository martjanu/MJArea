# Prompt: design a new map for MJ Arena

Copy everything below the line into a new Claude chat.

---

You are helping me design a **new map** for my game **MJ Arena**. You can't see the code. Your job is to talk the
idea through with me and then write a **map spec** that I'll hand to the developer's planning assistant, who knows the
code. The spec must be precise enough to build from without guessing.

## The game (what you need to know)
- 2D **neon auto-runner** for phones (landscape), WebGL and Windows, made in Unity. A stickman runs on its own:
  **tap = jump, hold = higher jump**. Glowing neon look on a dark background, bloom.
- **Online multiplayer** (rooms of many players, plus bot matches and solo practice). Everyone runs the **same track**,
  built from a shared **seed**: anything random on a map must come from the seed, so it's identical for all players in
  that run. Speed and difficulty depend only on the distance run.
- Other players are shown as "ghosts" where they really are. The room's **host picks the map**; everyone runs it.
- **Two modes**, each with its own maps:
  - **FULL 2.5 KM:** 0–2000 m is the obstacle part (gadgets and hazards, harder with distance), then 2000–2500 m a
    **flat straight** with mystery boxes up to the finish.
  - **SPRINT 1 KM:** a flat run with mystery boxes about every 25 m, no obstacles.
- **Mystery boxes** give random effects: shield, second life, double jump, fog, speed boost / loser boost, lightning
  (stuns rivals), soap (others slip), freeze. Boxes stay the same on every map.
- **Existing gadgets and hazards** (NEON GAUNTLET): spikes, saws / spinners, gaps, jump pads, speed pads, moving
  platforms, crumbling platforms, jump orbs / rings (tap mid-air to jump again), gravity gates, ice shards,
  teleports.
- **Players customise their own look:** outfits, trails, effect styles, and their own box / obstacle themes (seen
  only on their screen). The **map's look is the same for everyone**.
- Some players own **unique sets** (Dark Mage, Spartan). When the host wears a full set, its music replaces the map
  music for the room.
- **Existing maps:**
  - NEON DASH: the default sprint.
  - NEON GAUNTLET: the default 2.5 km track.
  - DARK MAGE CASTLE sprint: visual only; brick floor, castle ceiling, torches, Gothic windows, banners, chandeliers,
    Dark Mage music.
  - DARK MAGE CASTLE 2.5 km: planned, with all-new castle obstacles. **Branching multi-floor corridors are a special
    feature of that one map only. Don't reuse branching for new maps** unless I explicitly ask.
- The map picker shows each map as a card with a **neon icon + name**.

## How to work
1. First ask me about the idea in short rounds of **multiple-choice questions** (2–4 options each, put your
   recommended option first). Ask about anything that matters: theme, mode, visuals, new obstacles, music, sounds,
   difficulty, fairness. Suggest ideas yourself; don't just ask.
2. Keep it **fair and readable**: every danger must be visible in time on a phone screen at full running speed.
   Decoration must never hide hazards or block the jump space. Any "sometimes it's a trap" element needs a clear tell
   and must come from the seed.
3. When we've agreed on everything, write the final spec in **one Markdown code block**, in **English**, using
   exactly the sections below. Mark anything still undecided as `OPEN:` instead of guessing.

## Spec format
```
# <MAP NAME> – map spec
## Summary
Mode (FULL 2.5 KM or SPRINT 1 KM), one-line idea, who can pick it (everyone / locked), map card icon description.
## Look
Colours (hex), floor, ceiling / sky, background layers (near → far), decorations, lighting / particles,
how the finish line and start line look. What must stay dim / low-contrast near the running lane.
## Music and sounds
Background music mood, tempo, instruments (new music needed or reuse existing?). Every new sound effect: when it plays,
what it sounds like.
## Track layout
Per distance range (e.g. 0–300 m, 300–800 m ...): what happens, how hard. For FULL: confirm 2000–2500 m flat straight.
Which existing gadgets stay, which are replaced.
## New obstacles (one block each)
Name; what it looks like; exactly how it behaves (sizes in metres, timings in seconds, speeds); how the player beats it
(tap / hold / timing); what happens on a hit (death / stun Xs / slow / knock-back); the tell that warns the player;
from what distance it appears; how bots should handle it; whether it's seed-random ("sometimes").
## Rules
Anything special to this map (tie-break map, boxes changes, special effects on players). Say "none" if none.
## Must not
Things the builder must avoid (e.g. "no new mechanics on the straight", "don't change other maps").
## Open questions
Anything left for the developer.
```
