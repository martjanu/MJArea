# Spartan set – plan

A second secret themed set (after Dark Mage, `DARK_MAGE_PLAN.md`), designed by another player on 2026-11-01.
Build it in the main session after backlog item 10 (OBSTACLES tab) and Dark Mage; it uses the same mechanics
(extra style per slot + a SET button, unlock code, FOG slot, theme-specific sounds).

## Unlock (decided with the developer)
- Code **`aemilius_termopilis`** (exact case). It is 19 characters, longer than a nickname (max 10), so the
  **nickname field accepts codes**: the field lets you type longer text; when Save/Continue gets a secret code it
  unlocks the set, shows the message and **keeps the old nickname** (the code never becomes your name).
  Do the same for Dark Mage's `XS777` so both work the same way.
- Message: **"THIS IS SPARTA! Spartan set unlocked"** + unlock fanfare sound.
- Hidden until unlocked; bots never get it; others online see it like any style.

## Spec (as delivered, unchanged)

Theme: Heroic Spartan warrior of Thermopylae – red cloak, gold Corinthian helmet, spear and round aspis shield, everything alive with motion.
Colours: main Spartan red #D7262E, glow edge gold #FFC94A, accents bronze #CD7F32 and white-hot gold #FFF1B8 for flashes/sparks
Sounds: new sounds for: spear impact (lightning), shield clang (shield hit / shield wall forming), arrow volley + shield block (freeze), spear-from-sky whoosh + thud (teleport), shield shatter (GO), metal scrape/slide (soap slip), unlock fanfare
Customize: each piece is an extra "SPARTAN" option in its slot + a "SPARTAN SET" button (all at once)

| # | Slot | Look (shape, colour, motion) |
|---|---|---|
| 1 | Hat / hair | Corinthian helmet: gold outline, T-shaped eye/nose opening (no face details), tall front-to-back crest of red horsehair drawn as 5–7 curved strands with gold glow; strands ripple in a continuous wave from front to back while running and flare up on jumps |
| 2 | Top | Bronze muscle cuirass (simple outline: chest curve + abs line) with gold glow edge; red cloak attached at the shoulders, flowing behind and flapping (sine wave, faster when running); pteruges skirt of 5–6 vertical leather strips at the hips that swing with each step; subtle gold shimmer sweeping over the armour every ~2 s |
| 3 | Pants | none – legs bare; bronze/gold greaves (knemides) on both shins as simple glowing shapes, with a glint flash on landing |
| 4 | Gloves / hands | Front hand holds a spear (long line, leaf-shaped gold tip, tip glows); back arm carries a small round aspis shield (red fill, gold rim, gold Λ in the centre); spear bobs with the run, shield bounces slightly |
| 5 | Shoes | Sandals: sole line + criss-cross straps winding up to just below the knee, in bronze with gold edge |
| 6 | Trail | Small flaming spears (gold shaft, orange-red fire at the tip) emitted from behind the runner at chest height, flying backwards and fading out; spacing ~one spear per 0.15 s, width ~torso size, colours red→gold→transparent, flicker of the flames |
| 7 | Shield | Shield wall: each shield layer (up to 3) appears as one round aspis (red fill, gold rim, Λ) placed in front of the runner; with 2–3 layers they stand side by side/overlapping like a phalanx wall; on hit the outer shield cracks and shatters into gold shards |
| 8 | Lightning | A flaming spear falls from the sky and sticks into the ground next to the target with a gold impact flash and ring shockwave + a few sparks; spear remains stuck for the 1 s stun, then fades |
| 9 | Soap (slip object) | A dropped shield lying upside down on the track (flat ellipse, red + gold rim), slowly rocking; on slip it slides forward a bit with metal sparks |
| 10 | Freeze | For 3–4 s: arrows rain from above (thin gold/red lines falling diagonally); the frozen runner crouches behind his raised shield (pose change) and arrows thud/stick into the shield and ground; at the end the arrows fade and he stands up and keeps running |
| 11 | Teleport | Vanish: player disappears in a gold flash streak upwards. Appear: a glowing gold spear drops from the sky and sticks into the ground at the destination, with a flash + dust ring, and the runner appears at the spear's spot (spear fades after) |
| 12 | Fog | Red-brown battle dust fog; its leading edge is a line of standing round shields (red with gold rims, Λ) forming a wall, shields bob slightly and glow gold at the rims |
| 13 | Boxes | Mystery boxes replaced by mini gold round shields with a Λ (and a small "?" glow if needed for readability), slowly spinning on their vertical axis, gold glow pulse |
| 14 | GO countdown | Each number 3-2-1 appears hammered onto a big round shield (shield drops in with a clang, number glows gold); on GO the shield shatters into gold shards flying outward with a flash |
| 15 | Obstacle theme | Spikes drawn as rows of mini Spartan soldiers (simple stickman with helmet crest) holding spears straight up – the spear tips are the dangerous points, exactly where the spikes were; saws as spinning round shields with spear-tip edges; platforms as bronze/marble slabs with gold edge; red + gold palette. Shapes, hitboxes and positions unchanged |

Notes / wishes: Everything should be animated – crest hair waves, cloak flaps, skirt strips swing, gold shimmer/effects on the armour. Keep forms simple and readable on small phone screens; dark red parts always need the bright gold glow edge. Secret name is case-sensitive: only "aemilius_termopilis".

## Implementation notes (for the builder)
- **Gloves slot holds the weapons**: spear in the front hand, aspis on the back arm (follow the arm joints; the
  spear angle follows the forearm, kept roughly upright).
- **Shield wall** differs from the ring shields: per layer one aspis in front of the runner, layers side by side;
  the break burst becomes gold shards. Ghosts must draw it from `ShieldLayers` + their look.
- **Trail** is not a TrailRenderer: small spear objects emitted every ~0.15 s that fly back and fade (pool them).
- **Freeze** needs a new frozen pose (crouching behind a raised shield) plus falling arrows that stick and fade.
- **Lightning / teleport** both drop a spear from the sky: share one "falling spear" effect.
- **Obstacle theme**: spikes become rows of mini soldiers with spears up – visuals only, the spike colliders and
  their positions stay exactly as they are.
- **New sounds** (numpy, `Sfx` + `SfxFiles` + `SfxGain` together): spear impact, shield clang, arrow volley +
  block, spear whoosh + thud, shield shatter, metal scrape, unlock fanfare. Only when the Spartan style is in use.
- Keep the `Look` packing in mind: a SPARTAN style index per slot (next after DARK MAGE) must still fit 4 bits.
