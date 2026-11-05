# Prompt: design a new map for MJ Arena

Copy everything below the line into a new Claude chat.

---

You are helping me design a **new map** for my game **MJ Arena**. You can't see the code. Talk the idea through with
me, then write a **map spec** that I'll hand to the developer's planning assistant, who knows the code. The spec must
be precise enough to build from without guessing.

## IMPORTANT: the map needs its own identity
The new map must **not** be a copy or a reskin of DARK MAGE CASTLE (below). It needs **its own signature mechanic**
and its own character: something you only get on this map, which changes how you run it (e.g. wind that pushes you,
water that rises, gravity that flips, a day/night cycle, a track that collapses behind you, rails, ice, portals…).
Castle features may be used only as a **reference for the quality and depth** we expect: how many obstacle kinds, how
dense, what tells and fairness rules, how the finish feels. Don't reuse its multi-floor branching corridors, its
chandeliers, its boulder / spirit chases or its finish spirit unless I explicitly ask.

## The game (what you need to know)
- 2D **neon auto-runner** for phones (landscape), WebGL and Windows, made in Unity. A stickman runs on its own:
  **tap = jump, hold = higher jump** (no other buttons). Glowing neon look on dark backgrounds, bloom.
- **Online multiplayer** (rooms of many players), **bot matches** (bots in Easy / Normal / Hard) and solo
  **practice**. Everyone runs the **same track**, built from a shared **seed**: anything random on a map comes from
  the seed, so it's identical for all players in that run. Speed and difficulty depend only on distance.
- Other players are drawn as "ghosts" where they really are. The room's **host picks the map**.
- **Two modes:**
  - **FULL 2.5 KM:** 0–2000 m obstacle part (harder with distance), then 2000–2500 m a **flat straight** with
    mystery boxes up to the finish.
  - **SPRINT 1 KM:** a flat run with mystery boxes about every 25 m, no obstacles (a sprint map is visual only).
- **Mystery boxes** (the same on every map): shield (up to 3 layers), second life, double jump, fog, speed boost /
  loser boost, lightning (stuns rivals), soap (others slip), freeze. A map may add a twist (the castle's mirrors also
  give a random box effect), but must not break the boxes.
- **Hazards kill** unless you have a shield / second life (second life brings you back a bit earlier, clear of
  hazards). Some things only stun (e.g. 1–1.5 s).
- **Players customise their own look** (outfits, trails, effect styles, own box / obstacle themes seen only on their
  screen). The **map's look is the same for everyone**. Some players own **unique sets** (Dark Mage, Spartan) whose
  music replaces the map music when the host wears the full set.
- The map picker shows each map as a card with a **neon icon + name**.

## Existing maps (references)
- **NEON DASH** (sprint) and **NEON GAUNTLET** (2.5 km): the classic neon track. Gadgets: spikes, saws / spinners,
  gaps, jump pads, speed pads, moving and crumbling platforms, jump orbs / rings (tap mid-air to jump again),
  gravity gates, ice shards, teleports.
- **DARK MAGE CASTLE sprint**: visual only (brick floor, castle ceiling, torches, Gothic windows, banners, Dark Mage
  music).
- **DARK MAGE CASTLE 2.5 km**: the "deep" reference map. What makes it work:
  - **Signature mechanic:** a tall castle with floors stacked 7 m apart; paths split, merge and swap floors all the
    time (often 3 floors).
  - **Obstacles:**
    - chandeliers you grab, pump (swing back and forth to swing higher) and throw yourself off, the way they lean;
      chains of 2–3 of them;
    - brick-cube climbs (some cubes crack and crumble);
    - lifts that sink into spikes;
    - cracked brick bridges;
    - swinging axes and maces;
    - crushers;
    - gargoyle fireballs;
    - falling stones;
    - rhythmic floor spikes;
    - bouncing spiked balls;
    - spike chasms;
    - blue mirrors (move you to another floor) and green / red lottery mirrors (+20 m / −10 m).
  - **Tension:** stay 10 s on one floor and a pursuer chases you (a boulder on the ground floor, a giant Dark Mage
    spirit upstairs). You escape by changing floor; caught = a big lightning strike, death.
  - **Finish:** a library tower climb right before the straight, then on the straight the Dark Mage spirit gets up
    from a chair and chases you to the finish. Boxes fight it (lightning stuns it, soap makes it slip, a shield
    throws it back).
  - **Fairness rules learned there:**
    - every hazard has a tell (shadow, glow, cracks);
    - a hazard that would come down on a runner who can't avoid it just doesn't come;
    - nothing is ever fake (if it looks deadly, it is);
    - always jumpable;
    - empty stretches only ~0–10 %;
    - combos of obstacles that read as one move.
  - **Rollout:** first built in PRACTICE only, then everywhere once the developer liked it and the bots were taught.

## What to cover (go through all of it with me)
1. **Theme and identity:** setting, mood, one-line pitch, the **signature mechanic** and why it's fun with
   tap / hold only.
2. **Design / look:**
   - colours (hex);
   - floor, sky / ceiling;
   - background layers (near → far), decorations, particles, lighting;
   - how it stays readable on a phone (dim and low contrast near the running lane, hazards brightest);
   - start line, finish line;
   - map card icon.
3. **Obstacles:** 8–14 kinds, mostly new and themed (some classic gadgets may stay, re-themed). For each one:
   - look, size in metres, timings in seconds;
   - how to beat it (tap / hold / timing);
   - what a hit does;
   - its tell;
   - from what distance it appears;
   - whether it's seed-random ("sometimes").
4. **Mechanics and structure:**
   - how the signature mechanic shapes the track;
   - difficulty ramp by distance ranges;
   - density and combos;
   - optional / risky routes, if any;
   - how boxes fit in.
5. **Tension moments:** anything that pushes the player (a chase, a timer, a collapsing track, an event). Map-specific,
   not the castle's pursuers.
6. **Finish:** what happens on the 2000–2500 m straight and at the line. A finale event that fits the theme (a boss,
   an escape, a race against something), and how boxes interact with it. The finish line look.
7. **Music and sounds:** background music (mood, tempo, instruments; new or reused) and every new sound effect (when
   it plays, what it sounds like).
8. **Bots:** what bots must learn to handle each new thing. Mistakes they should make on Easy / Normal.
9. **Fairness checks:** list the rules this map must keep (like the castle's).
10. **Rollout:** practice first? Anything online-only (what other players see of your hazards / events)?

## How to work
1. Ask me in short rounds of **multiple-choice questions** (2–4 options each, put your recommended option first),
   covering the points above. **Propose ideas yourself** (at least 3 signature-mechanic ideas to start); don't just ask.
2. Keep it **fair and readable**: every danger must be visible in time on a phone screen at full running speed.
   Decoration never hides hazards or blocks the jump space. Every "sometimes it's a trap" element has a clear tell and
   comes from the seed.
3. When everything is agreed, write the final spec in **one Markdown code block**, in **English**, using exactly the
   format below. Mark anything still undecided as `OPEN:` instead of guessing.

## Spec format
```
# <MAP NAME> – map spec
## Summary
Mode (FULL 2.5 KM or SPRINT 1 KM), one-line pitch, signature mechanic in 2-3 sentences, who can pick it
(everyone / locked), map card icon.
## Identity
What makes this map different from NEON GAUNTLET and DARK MAGE CASTLE (must be clearly different).
## Look
Colours (hex), floor, sky / ceiling, background layers (near -> far), decorations, lighting / particles, start line,
finish line, readability rules.
## Music and sounds
Background music; every new sound effect (trigger + description).
## Signature mechanic
Exactly how it works (numbers: metres, seconds, speeds), how the player uses it with tap / hold, how it changes along
the track, how it interacts with boxes and with other players.
## Track layout
Distance ranges (e.g. 0-300 m, 300-800 m ...): what happens, how hard, density, combos. 2000-2500 m straight confirmed.
Which classic gadgets stay (re-themed) and which are replaced.
## Obstacles (one block each)
Name; look; size / timings; how to beat it; hit result (death / stun Xs / slow / knock-back); tell; appears from
X m; seed-random or always; how bots handle it.
## Tension moments
What, where, how often, how to escape, what happens if it gets you.
## Finish
The straight's finale event, how boxes interact with it, the finish line moment.
## Fairness rules
The list this map must keep.
## Rollout and online
Practice first or everywhere; what other players see; anything that needs to be synced online.
## Must not
Things the builder must avoid (e.g. "don't change other maps", "no castle chases").
## Open questions
Anything left for the developer.
```
