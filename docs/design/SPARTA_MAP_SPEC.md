# MJ Arena — map spec: SPARTA (THE HOT GATES)

Status: approved by the owner ("Tinka") 2026-11-05, v1. Decisions made later are in `docs/design/SPARTA_MAP_PLAN.md` (they win
where they differ). Build first in PRACTICE only, then everywhere once the owner likes it and the bots are taught
(same rollout as DARK MAGE CASTLE).

Two maps:
- **SPARTA sprint (1 km)**: visual only (same look, music, finish line; no obstacles).
- **SPARTA 2.5 km**: everything below.

## 1. Theme and identity
- **Setting:** the pass of Thermopylae, 480 BC, at dusk: a narrow road between a cliff and the sea, the Spartan
  phalanx holding it, the Persian army beyond. Ancient, heavy, warlike, not a party: bronze and blood-red, dust and
  embers.
- **Pitch:** "Run the shields of the 300."
- **Signature mechanic: the SHIELD ROAD** (running on the phalanx).
  - The track has two layers:
    - the GROUND: the dusty road of the pass;
    - the SHIELD ROAD: the top rim of the shields of Spartan phalanx blocks, standing in the pass and marching in
      place.
  - The shields bob up and down with the march step, on the music beat: one step every 2 beats at 128 BPM = 0.94 s.
  - **PHALANX PUSH:** jump while the shields are rising and the hoplites heave you, +40 % higher jump. A jump on the
    falling half is a normal jump.
- **Why it's fun with tap / hold only:**
  - you read a rhythm (the shields' glow pulse) and time your taps to it for big jumps;
  - you choose a layer: the GROUND is simpler but brings the cavalry (section 5); the SHIELD ROAD is safe from the
    cavalry but has spear hedges and gaps.
- **Determinism:** the phalanx blocks don't travel. They are fixed in the world (seed + distance); only the in-place
  march animation cycles, on a global clock (like the castle's rhythmic spikes). Every player meets the same geometry.
- **Not the castle:** no stacked floors, chandeliers, boulder / spirit chases or mirrors. The layer switch is a
  moving, rhythmic platform layer (the phalanx), not floors and corridors.

## 2. Design / look
Palette (owner: bronze + red, less neon than the other maps; painted / ember glow, low bloom on scenery):

| Use | Hex | Notes |
|---|---|---|
| Sky top | #120D14 | near-black violet |
| Sky horizon band (dusk) | #7A3B1E → #3A1A16 | low sun behind the Persian camp |
| Far cliffs / mountains | #24171A | silhouettes, no glow |
| Sea (far) | #1B2433 | dull, small moving highlights #4A5A70 |
| Ground road | #3B2E25, edge line #8A6A48 | dust, dim; thin warm edge line only |
| Bronze (shields, helmets, platforms) | #C08A4A, glow #E0A85E at 35 % | soft glow only on the shield rims you run on |
| Spartan crimson (cloaks, crests) | #9E2433 | dim, decorative |
| Hazards | #FF4A3D core, #FFB08A hot edge | the brightest thing on screen, full bloom |
| Tells (warnings) | #FFD27A | glints, glow pulses, ground marks |
| Embers / particles | #FF8A3D at 20–40 % | sparse |

Layers (near → far):
- **Foreground:** occasional dark rocks and spear tips at the bottom edge, very dark (#0E0A0C), never covering the
  lane.
- **Running lane:**
  - the ground road;
  - the phalanx blocks: dark bronze hoplite silhouettes, faces hidden by Corinthian helmets, crimson crests, round
    shields with a red λ;
  - only the shield top rim glows: it is the walking surface.
- **Near background:** on the left the old Phocian wall (ruined stones); Spartan reserves sitting, spears up; small
  campfires.
- **Mid:** the cliff face on one side, a glimpse of the sea on the other, Persian banners on poles in the distance.
- **Far:** the Persian camp with thousands of tiny campfire dots, the dusk band, Xerxes' gold tent glowing faintly
  (foreshadowing the finale).

Particles: dust kicked up by the march, on the beat; drifting embers; now and then an arrow streak high in the far sky
(decorative, never in the lane); sea spray near wave sections.

Lighting: warm low key light from the dusk band; the lane slightly lit; the background darker and lower contrast; low
bloom except on hazards and tells.

Phone readability:
- background desaturated and dim;
- running surfaces get one thin warm edge line;
- hazards are the only saturated red-hot objects;
- shield-rise tell: the rims brighten for 1 beat.

Start line: two kneeling hoplites with shields crossed over the lane, a bronze arch reading ΘΕΡΜΟΠΥΛΑΙ
(Thermopylae), a war-horn blast at "GO".

Finish line: see section 6.

Map card icon: a round bronze shield (ring #C08A4A) with a red λ (#B3263A), one spear diagonally behind it, the name
SPARTA under it in bronze.

## 3. Obstacles (13 kinds)
Sizes in metres; the player is ~1.8 m tall. Timings in seconds or beats (1 beat = 0.469 s at 128 BPM). All cycling
hazards run on the global clock, so they are the same for everyone at the same time.
Developer: where a distance in metres is given as "reaction space", scale it to the current run speed.

1. **Phalanx block (Shield Road)**
   - Look / size: a 6–24 m long block of hoplites; the walkable shield rim is 2.2 m above the ground, bobbing
     2.0 ↔ 2.5 m.
   - Behaviour: bobs every 2 beats (0.94 s); the rising half = PHALANX PUSH (+40 % jump).
   - Beat it: run on it; tap on the rising half for a big jump.
   - Hit: none (it's a platform). Running into the block's front face from the ground = bump: stun 1 s, knocked back
     1 m.
   - Tell: the rims brighten for the rising half; a dust puff on each step.
   - From 0 m. Seed-random: length, position.
2. **Shield launch** (re-themed jump pad)
   - Look / size: a kneeling hoplite with his shield tilted up, 1.2 m wide.
   - Behaviour: step on it → launched 6 m high, 8 m forward.
   - Beat it: run onto it (no tap needed); hold in the air to stretch the jump.
   - Hit: none.
   - Tell: the shield glows #FFD27A, the hoplite's arm braces.
   - From 0 m. Seed-random: yes.
3. **Spear hedge**
   - Look / size: the front rank's spears (dory) on the shield road, a horizontal line of spear points 0.6 m above the
     rim, 2 m deep.
   - Behaviour: 4-beat cycle: 2 beats lowered (deadly), 2 beats raised (safe).
   - Beat it: jump over while lowered (a normal tap clears it), or pass under while raised.
   - Hit: kill.
   - Tell: the spear tips glint and tilt 1 beat before lowering.
   - From 300 m. Seed-random: phase offset.
4. **Phalanx gap**
   - Look / size: a 3–7 m gap between two blocks.
   - Behaviour: static.
   - Beat it: jump across (PHALANX PUSH for 6–7 m gaps).
   - Hit: not lethal: you fall to the GROUND layer (which may start the cavalry timer).
   - Tell: the block's edge rim is brighter and its last hoplite turns his shield outward.
   - From 300 m. Seed-random: width.
5. **Caltrops** (re-themed spikes)
   - Look / size: bronze-iron spikes on the ground, 0.4 m high, 1–4 m patches.
   - Behaviour: static.
   - Beat it: tap over.
   - Hit: kill.
   - Tell: red-hot points.
   - From 0 m. Seed-random: yes.
6. **Hot spring vent** (Thermopylae = "hot gates")
   - Look / size: a sulphur vent in the ground, 1.2 m wide.
   - Behaviour: bubbles 1 s → a steam column 3.5 m tall for 1 s → rests 2 s.
   - Beat it: pass while it rests, or jump over the column top in the rest-to-bubble window.
   - Hit: kill (scald).
   - Tell: yellow bubbling and a hiss 1 s before; the ground glows.
   - From 500 m. Seed-random: phase.
7. **Wicker wall** (Persian gerron)
   - Look / size: a wall of wicker shields on the ground, 1.6 m (low) or 2.4 m (tall).
   - Behaviour: static.
   - Beat it: low: tap or hold jump; tall: needs a shield launch or a PHALANX PUSH from a nearby block.
   - Hit: bump, stun 1 s (not lethal).
   - Tell: a clear silhouette, dim red outline.
   - From 500 m. Seed-random: yes.
8. **Ruined Phocian wall** (re-themed crumbling platform)
   - Look / size: stone wall steps 1–3 m high, 2–4 m long.
   - Behaviour: crumbles 0.6 s after you touch it.
   - Beat it: keep moving, hop from wall to wall.
   - Hit: you fall to the ground (not lethal itself).
   - Tell: the cracks glow when stepped on.
   - From 600 m. Seed-random: yes, sometimes.
9. **Arrow volley**
   - Look / size: arrows rain on a 6–10 m ground zone.
   - Behaviour: warning 1.5 s → arrows 0.8 s.
   - Beat it: be on a SHIELD ROAD block over the zone (the hoplites raise a shield roof: safe), or be outside the
     zone.
   - Hit: kill.
   - Tell: a Persian horn; a red shadow zone on the ground grows over the 1.5 s; streaks in the sky.
   - From 800 m. Seed-random: yes (zones and timing).
10. **Immortal ambush**
    - Look / size: an Immortal (gold-masked, "300"-style) rises from a ditch beside the lane and swings a sword at
      0.4–1.4 m height.
    - Behaviour: rises 0.8 s → swings 0.3 s → sinks.
    - Beat it: jump over the swing.
    - Hit: kill.
    - Tell: the mask glints #FFD27A and the ditch glows 0.8 s before.
    - From 900 m. Seed-random: yes.
11. **Sea surge**
    - Look / size: on sea-side stretches a wave washes across the low road, 4–8 m wide, 1.2 m high.
    - Behaviour: rolls in over 1.2 s, holds 0.6 s, recedes.
    - Beat it: jump over the crest, or wait on a raised rock / block.
    - Hit: stun 1.5 s and pushed back 2 m (not lethal).
    - Tell: a foam line forms 1.2 s before; a spray sound.
    - From 1000 m. Seed-random: yes.
12. **Cliff overhang** (hold-control test)
    - Look / size: a rock ceiling at 3.2 m over the ground for 4–8 m (over a gap or caltrops).
    - Behaviour: static.
    - Beat it: a short-to-medium jump; a full hold hits the rock.
    - Hit: bump: stun 0.6 s, then you drop straight down (you can land in the hazard below).
    - Tell: the rock's underside lit dim orange; dust drips.
    - From 1100 m. Seed-random: yes.
13. **Rolling Persian shield** (re-themed spiked ball)
    - Look / size: a spiked, bronze-studded wicker shield, Ø 1.2 m, rolling on the ground against the run direction.
    - Behaviour: rolls at 4 m/s from a ramp.
    - Beat it: jump over.
    - Hit: kill.
    - Tell: a rumble and a dust trail ahead of it.
    - From 1300 m. Seed-random: yes.

Kept classics (re-themed): jump pad → shield launch; spikes → caltrops; crumbling platform → Phocian wall; spiked
ball → rolling shield. Not used: saws, gravity gates, teleports, ice (off-theme).

Fairness:
- every hazard has a tell;
- nothing fake;
- always jumpable;
- an arrow volley never starts on a zone where a runner can neither leave nor reach a shield roof in time (it simply
  doesn't fire);
- an Immortal never rises within 0.6 s of a landing spot;
- an overhang never sits over an unavoidable death unless a lower route exists.

## 4. Mechanics and structure
How the Shield Road shapes the track:
- the track alternates GROUND stretches with PHALANX blocks;
- blocks come alone (6–12 m) or in chains of 2–4 blocks with gaps between them;
- you get up onto a block by:
  - a shield launch;
  - a PHALANX PUSH from the previous block;
  - a jump from a Phocian wall step;
  - a normal hold jump from the ground (the rim is 2.0–2.5 m high, so hold-jump on the low half of the bob);
- you come off where the block ends, or by falling into a gap.

Difficulty ramp:

| Distance | Content | Empty stretches |
|---|---|---|
| 0–300 m | Ground + caltrops; the first single blocks with shield launches; teaches PHALANX PUSH (a shield-launch ramp onto a block, then an easy gap) | ~10 % |
| 300–800 m | Block chains with gaps, spear hedges (slow phase), hot springs, wicker walls; the first cavalry chase (section 5) | ~8 % |
| 800–1400 m | Arrow volleys (roof vs run out), Immortal ambush, sea surge, crumbling Phocian wall, overhangs; combos | ~5 % |
| 1400–2000 m | Long chains (3–4 blocks) where hedge + gap + PHALANX PUSH read as one move; volleys over mixed ground and blocks; rolling shields on the ground under the blocks | ~2 % |
| 2000–2500 m | The finale straight (section 6) | — |

Combos that read as one move (examples):
- Shield launch → land on a block → PHALANX PUSH over a 7 m gap → a spear hedge on the far block (jump timed with the
  hedge phase).
- A volley warning on the ground: run up a Phocian wall step onto a block, where the shield roof saves you.
- An overhang above caltrops: a short jump only, then a hot spring vent right after.
- Gap → fall to the ground → a rolling shield coming at you → a shield launch back up.

Risky / optional routes:
- **High road:** in chains, a bonus shield launch lifts you onto a block's raised standard-bearers' shields (3.5 m), a
  short upper rim. It skips one hazard and holds a mystery box, but a missed PHALANX PUSH drops you to the ground,
  into cavalry territory.
- **Ground road:** always possible under the blocks; it has caltrops and rolling shields. It is shorter (no
  climbing), but staying on it triggers the cavalry.

Boxes:
- the same set as every map, placed on both layers (more on the high road);
- map twist "Aspis": sometimes (seed), at the end of a 3-block chain, a hoplite holds out a spare shield. Grabbing it
  = +1 shield layer (still capped at 3). At most 2 per run, never in the last 500 m. It doesn't replace boxes or
  change their effects.

## 5. Tension: the Persian cavalry
- **Rule:** stay on the GROUND for 8 s in a row and the Persian cavalry comes.
- **Warning:** a horn behind you, a dust cloud rising at the left edge of the screen, the ground shakes (low screen
  shake). Rider silhouettes appear behind.
- **Chase:** after a 3 s warning the riders gallop in, gaining on you (a speed bonus that grows with distance).
- **Escape:** get onto any PHALANX block, a Phocian wall top or a shield launch. The riders crash into the shield wall
  and break off: the shields flash, a bronze clang.
- **Caught:** trampled.
  - Shield: loses 1 layer and you are thrown forward 2 m.
  - Second life: used.
  - Otherwise: death.
- **Fairness:**
  - the chase never starts within 3 s of the finale straight;
  - a block or launch is always reachable within ~6 s of the warning;
  - the timer resets the moment you are on a block.
- **Per player:** every player has their own cavalry, visible only to them; ghosts don't see your riders.
- **Boxes vs the cavalry:** lightning stuns them 1.5 s; soap makes the horses slip and fall back 6 m; freeze stops them
  1 s; a shield doesn't stop them (it is used up as above).
- **Not the castle:** it's the ground layer only and the fix is to climb onto the phalanx, not a floor-change rule with
  boulders or spirits.

## 6. Finish: Xerxes' throne (2000–2500 m)
- **2000 m:**
  - the pass opens onto a flat straight;
  - the phalanx stands in two rows lining the road (spectators, shields beating in time), so there are no
    shield-road blocks here;
  - mystery boxes as standard.
- **2050 m:** a deep war horn, then Xerxes' golden throne appears behind every player (per player, like the cavalry):
  - carried on a litter by 8 bearers, flanked by 4 Immortals, glowing gold #FFC85A;
  - it chases you to the line, starting slower than you and accelerating with distance;
  - caught = the Immortals cut you down:
    - Shield: −1 layer and you are knocked forward;
    - Second life: used;
    - Otherwise: death.
- **Boxes vs the throne:**
  - lightning: stuns it 1.5 s (the bearers drop to their knees);
  - soap: the bearers slip and the throne tips, losing 10 m;
  - shield: when the throne catches you, the shield takes the hit and throws the throne back 15 m;
  - freeze: freezes it 1 s;
  - fog: no effect on it;
  - speed / loser boost: you simply outrun it.
- **Finish line:**
  - a giant bronze statue of Leonidas (dark bronze, crest glowing crimson) with shield and spear raised over the road;
  - the line is a row of planted spears;
  - above them, carved and lit: ΜΟΛΩΝ ΛΑΒΕ ("come and take them");
  - crossing it: the phalanx roars and beats its shields, the throne stops at the line and the Immortals step back, a
    burst of embers.

## 7. Music and sounds
Music (new; see also `docs/design/SPARTA_MAP_PLAN.md`):
- a ~128 BPM epic war-drum track: deep taiko-style drums, low brass horns, a lyre motif, a dark synth bass under it;
- the shields' march step is locked to the beat (2 beats per step);
- layers rise with distance: +drums at 800 m, +horns at 1400 m, a full choir "hey" shouts on the finale straight;
- the sprint map uses the same track;
- if the host wears the full Spartan set, its music replaces this, as on the other maps.

New sounds:

| Event | Sound |
|---|---|
| March step (each bob) | Soft unison stomp + bronze shield rattle (quiet, rhythmic) |
| PHALANX PUSH jump | The hoplites' grunt "HA!" + a shield-bash whoosh |
| Shield launch | Heavy shield thump + a rising whoosh |
| Spear hedge lowering | Wooden creak + a metallic glint "shing" |
| Hot spring vent | Bubbling, then a sharp steam hiss |
| Arrow volley warning | A Persian horn (nasal, distant), then whistling arrows rising |
| Arrow impact / shield roof | Dense thuds into the earth / hard clacks on bronze |
| Immortal rise | A short metallic scrape + a low growl |
| Sea surge | A rolling wave + a spray crash |
| Overhang bump | A dull rock knock + a dust trickle |
| Rolling shield | Wicker rumble + bronze stud clatter |
| Cavalry warning / chase | A distant horn → hoofbeats rising; the crash into the shield wall = a huge bronze clang |
| Throne appears | A deep war horn + a gong |
| Throne slowed by a box | The bearers' shout and stumble |
| Finish | Phalanx roar + shield beating + a lyre sting |

## 8. Bots
Bots must learn:
- the shield bob phase (a PHALANX PUSH on the rising half when a gap is longer than a normal jump);
- the spear hedge cycle (jump only in the lowered window, or pass while raised);
- gap widths (which need a PUSH);
- volley zones (get onto a block or leave the zone during the 1.5 s warning);
- the hot spring cycle;
- Immortal timing;
- the sea surge (jump the crest);
- the overhang hold length (a short jump);
- the cavalry rule (climb onto a block before 8 s on the ground; after the warning, head for the nearest block or
  launch);
- the finale throne (use lightning / soap / freeze on it when it is close behind).

Mistakes by difficulty:

| | Easy | Normal | Hard |
|---|---|---|---|
| PHALANX PUSH | Never times it (misses 6–7 m gaps, falls to the ground) | Times it ~60 % | ~95 % |
| Spear hedge | Sometimes jumps in the raised phase and lands in it (~20 %) | ~5 % | ~0 % |
| Overhang | Often over-holds (~40 %) | ~15 % | Rarely |
| Cavalry | Stays on the ground too long, often caught (but usually has time to climb) | Occasionally late | Climbs early |
| Volley | ~25 % caught | ~8 % | ~1 % |
| Throne boxes | Uses boxes randomly | Saves lightning / soap for the throne half the time | Always saves one for the throne |

## Open points
- Exact shield-bob reaction values (in metres) at different run speeds: the developer should check them against the
  current speed curve.
- Whether the "Aspis" spare-shield twist stays: easy to drop if it hurts balance. Kept on 2026-11-07, see
  `docs/design/SPARTA_MAP_PLAN.md`.
- Bots' cavalry and throne must be per bot (each bot has its own pursuer), like the players'.
