# Spartan set – plan

A second secret themed set (after Dark Mage, `docs/design/DARK_MAGE_PLAN.md`), designed by another player on 2026-11-01.
Build it in the main session after backlog item 10 (OBSTACLES tab) and Dark Mage; it uses the same mechanics
(extra style per slot + a SET button, unlock code, FOG slot, theme-specific sounds).

## Unlock (decided with the developer)
- Code **`aemilius_termopilis`** (exact case). It is 19 characters, longer than a nickname (max 10), so the
  **nickname field accepts codes**: the field lets you type longer text; when Save/Continue gets a secret code it
  unlocks the set, shows the message and **keeps the old nickname** (the code never becomes your name).
  Do the same for Dark Mage's `XS777` so both work the same way.
- Message: **"THIS IS SPARTA! Spartan set unlocked"** + unlock fanfare sound.
- Hidden until unlocked; bots never get it; others online see it like any style.

## Spec v2 (2026-11-02, from the designer – replaces v1)

Theme: Heroic Spartan warrior of Thermopylae – gold Corinthian helmet with a waving crest, bronze armour and red cloak, spear and round aspis shield; epic and powerful.
Colours: main Spartan red #D7262E, glow edge gold #FFC94A, accents bronze #CD7F32, white-hot gold #FFF1B8 for flashes/sparks, Persian violet #2A0E3D (fog only, always with a violet/gold glow edge)
Unlock: secret code "aemilius_termopilis" (exact case, typed in the nickname field, never becomes the name) ; message: "THIS IS SPARTA! Spartan set unlocked"
Bots may get it: no
Customize: each piece is an extra "SPARTAN" option in its slot + a "SPARTAN SET" button
When set music/sounds play: only when the full SPARTAN SET is worn (all pieces). Host wearing the full set -> everyone in the room hears the Spartan music and sees/hears the Spartan countdown; solo (practice/bot match) -> only the player.

| # | Slot | Look (shape, colour, motion) |
|---|---|---|
| 1 | Hat / hair | Corinthian helmet: gold outline, simple T-shaped eye/nose opening (no face detail), tall front-to-back crest of red horsehair drawn as 5–7 curved strands with a gold glow edge; strands ripple in a continuous wave front-to-back while running and flare up on jumps |
| 2 | Top | Bronze muscle cuirass (chest curve + abs line) with gold glow edge; red cloak attached at the shoulders flowing behind, flapping (sine wave, faster with speed); pteruges skirt of 5–6 vertical strips at the hips swinging with each step; a gold shimmer sweeps over the armour every ~2 s |
| 3 | Pants | none – legs bare; bronze/gold greaves (knemides) on both shins, glint flash on landing |
| 4 | Gloves / hands | Front hand holds a spear (long line, leaf-shaped glowing gold tip); back arm carries a small round aspis (red fill, gold rim, gold Λ); spear bobs with the run, shield bounces slightly |
| 5 | Shoes | Sandals: sole line + criss-cross straps winding up to just below the knee, bronze with gold edge |
| 6 | Trail | Small flaming spears (gold shaft, orange-red fire at the tip) emitted from behind the runner at chest height, flying backwards and fading (red -> gold -> transparent, flame flicker). Scales with speed: slow = 1 short spear every ~0.25 s; full speed = a spear every ~0.1 s, longer and brighter, slight spread up/down |
| 7 | Shield (1–3 layers) | Growing phalanx of round aspides (red fill, gold rim, Λ): 1 layer = one shield in front of the runner; 2 layers = + a second shield above it (overhead cover); 3 layers = full shield wall (front, above and behind overlapping). Breaking a layer: the outermost shield cracks along a Λ-shaped line and bursts into gold shards with a flash; the rest stay |
| 8 | Lightning | A flaming spear falls from the sky and sticks into the ground right next to the target: gold impact flash, ring shockwave, sparks; the spear stays stuck during the 1 s stun, then fades |
| 9 | Soap (slip object) | A dropped shield lying upside down on the track (flat ellipse, red + gold rim), slowly rocking side to side |
| 10 | Slip animation (rival on your soap, 1 s) | The rival steps onto the shield and rides it like a sled: crouched pose, arms flailing, shield spinning under the feet, metal sparks trailing behind; at the end the shield flies off and fades |
| 11 | Freeze | For 3–4 s: arrows rain from above (thin gold/red diagonal lines); the frozen runner crouches behind his raised shield (pose change), arrows thud into the shield and ground and stick there; light frost glow on the shield rim. Ends: arrows fade out, he stands up and runs on |
| 12 | Teleport | Vanish: runner disappears in a gold streak upwards with a flash. Appear: a glowing gold spear drops from the sky and sticks into the ground at the destination, flash + dust ring, the runner appears at the spear (spear fades after) |
| 13 | Fog | "Shadow of the Persian Empire": dark violet-black haze (#2A0E3D fill, semi-transparent) rolling over the track; its leading edge is a wall of glowing gold Immortal masks (simple smooth oval mask outline with two narrow eye slits, gold #FFC94A glow – no other face detail) alternating with upright Persian spear tips, swaying slowly as if an army marches inside the fog; the masks' eye slits flicker faint violet-white now and then; thin violet glow line along the edge so the dark fog reads on the dark background |
| 14 | Boxes | Mini gold round shields with Λ (small "?" glow if needed), spinning slowly on their vertical axis, gold glow pulse |
| 15 | GO countdown | REPLACES "3-2-1-GO" with the words "THIS" – "IS" – "SPARTA!" on the same three countdown beats + start. Beat 1: "THIS" hammered onto a big round shield (shield drops in, word glows gold). Beat 2: "IS" on the shield, which shakes. Beat 3 (= the GO moment, race starts): "SPARTA!" in big bold gold letters (wider than the shield, red glow edge) as the shield shatters into gold shards flying outward with a flash and a short screen shake. Same timing as the normal countdown. Simple bold capital letters only (readable on phones). If the host wears the full set, everyone in the room sees it |
| 16 | Obstacle theme | Spikes = rows of mini Spartan soldiers (stickmen with crest helmets) holding spears straight up, the tips are where the spike points were; saws = spinning round shields with spear-tip edges; platforms = bronze/marble slabs with gold edge; trampolines = upturned shields; red + gold palette. Shapes, hitboxes and positions unchanged |
| 17 | Room waiting animation | Guard stance: crouched slightly behind the shield held in front, spear pointing up, cloak and crest waving gently; every few seconds a small spear-tip glint |

Sounds (new, one per event):
| Event | How it sounds |
|---|---|
| Jump | Leather and bronze armour rustle/clink as he pushes off (short, light) |
| Land | Dull heavy bronze "dumm" of greaves and armour on stone |
| Box open | Shield clang with a short bright metallic shimmer |
| Shield on | Heavy shield locking into place (deep metal "klonk") |
| Shield break | Bronze crack + shards tinkling away |
| Lightning | Whistle of a falling spear, then a deep impact boom |
| Soap drop | Shield clattering flat on the ground, wobbling ring |
| Slip | Metal scraping slide with sparks hiss |
| Freeze start | Whoosh of an arrow volley + rapid "thunk-thunk" into the shield |
| Freeze end | Shield lowered with a metal scrape + short exhale/war grunt |
| Teleport | Rising whoosh (vanish), spear impact "thud" + shimmer (appear) |
| Fog | Low ominous rumble of a marching army + distant deep Persian horn, faint metallic mask clinks |
| Crash | Armour collapse: heavy clatter of bronze plates, shield and spear hitting the ground + a pained groan |
| Finish | Spartan war cry "AROO! AROO! AROO!" – three rhythmic men's-choir shouts with a big drum hit on each |
| Countdown "THIS" / "IS" | Deep war-drum hit + shield clang on each word, second one higher in pitch |
| "SPARTA!" (start) | Big drum + shield shatter + full men's shout "SPARTA!" (synthesised choir-shout, short and punchy) |
| Unlock fanfare | Synthesised full men's shout "THIS IS SPARTA!" over a big drum hit and a shield crash, ~2 s |

Music (all new, generated by a synth):
| Track | Mood | Tempo (BPM) | Instruments / feel | Length, loops? |
|---|---|---|---|---|
| Menu | Calm before battle, proud and ancient | 80 | Soft low drone, slow frame-drum pulse, low male-choir "ahh" pad, distant horn motif | ~60 s, seamless loop |
| Race | Driving, heroic march, not tiring | 120 | War drums (taiko-like kick + toms), steady bass ostinato, low choir pad, short horn stabs every 8 bars; mid volume, no harsh highs | ~90 s, seamless loop |
| Customize | Armouring up, relaxed but proud | 95 | Light hand-drums, plucked lyre-like synth, gentle choir hum | ~45 s, seamless loop |
| Final sprint (tie-break) | Intense last stand | 145 | Fast double drums, rising choir, urgent horn phrases, pulsing bass | ~30 s, loop |
| Victory jingle | Glory, triumph | 110 | Horn fanfare + choir chord + big drum hit | ~4 s, plays once |

Notes / wishes: The start countdown says "THIS – IS – SPARTA!" instead of "3-2-1-GO" (same timing; "SPARTA!" is the start signal). Fog is the "Shadow of the Persian Empire" with gold Immortal masks and spear tips on its edge. Finish = "AROO! AROO! AROO!", unlock = shouted "THIS IS SPARTA!". Everything animated (crest waves, cloak flaps, skirt strips swing, gold shimmer on armour). Keep shapes simple and readable on phones; dark red and violet parts always get a bright glow edge. Set music must stay pleasant for long sessions (it plays for everyone when the host wears the full set): no shrill highs, balanced volume. Code is case-sensitive: only "aemilius_termopilis".

### Builder's notes on v2
- **Shouted words** ("SPARTA!", "THIS IS SPARTA!", "AROO! AROO! AROO!") can't be made intelligible with the numpy
  synth: make them as choir-like shout bursts with the right rhythm (one burst per word / syllable) and a drum
  hit, and say so to the developer; real voice clips would have to be recorded or supplied.
- The countdown words replace the numbers only in the countdown widget; the 3-2-1 timing and the start moment stay
  exactly the same (same as the host-priority GO rule in `docs/design/UNIQUE_SETS_PLAN.md`).
- Shield v2 layout (front / above / behind) replaces the v1 side-by-side wall.
- Fog v2 (Persian Empire, violet with gold masks) replaces the v1 shield-wall fog.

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
