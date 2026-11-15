# DARK MAGE CASTLE 2.5 km – more action (decided with the developer 2026-11-03)

Feedback on the built castle (`docs/design/CASTLE_2500_PLAN.md`, `LevelGenerator.Castle.cs`, `CastleGadgets.cs`): **too little
happens** and **every obstacle looks too small**. Castle map only; NEON GAUNTLET and the sprints stay unchanged.
Everything stays seed-based (same for every player), difficulty still by distance, 2000–2500 m straight unchanged.

## 0. PRACTICE only first
- Build all of this **only for PRACTICE** on the castle map for now. Online rooms and bot matches keep the current
  castle unchanged (so bots don't need to handle the new things yet).
- If the developer likes it, the next step is to switch it on everywhere and **teach the bots** the new gadgets.

## 1. Bigger obstacles: ×1.5
- Books, walls, illusion walls, barrels / cannonballs, bats, chandeliers, levers / bookshelves, doors: drawn and
  collided **×1.5**. Walls that become taller than a full jump must be capped or made jumpable (the jump height
  doesn't change) – keep everything beatable.
- **Mirrors bigger** (blue and lottery mirrors clearly larger than the runner, ~×1.5–2).

## 2. No empty stretches, more floors
- Calm stretches: from ~45 % → **~10–15 %** at the start, almost none further on. Obstacles denser.
- **Almost always several floors**: shared one-floor stretches become rare and short; paths split / merge / swap
  floors all the time (often three floors). Ways up and down as before (chandeliers, mirrors, platforms, holes) plus
  the new brick cubes (below).
- **More chasms** on every floor.
- **Combinations**: obstacles placed as short sequences that read as one move (e.g. bats → barrel → chasm, axe →
  spikes → cube steps), not one-by-one with flat floor between.

## 3. New / changed gadgets
- **Chandelier chains**: **2–3 chandeliers in a row** in the air, swing-and-tap from one to the next like the ring
  chains. Under them, from the seed: **sometimes a spike chasm** (miss = death), **sometimes the floor below** (miss =
  drop down and keep running).
- **Floating brick cubes**: brick blocks hanging in the air as **steps up** to a higher floor (sometimes over a chasm).
  **Some crumble** shortly after you land on them; tell: **cracks** on those cubes.
- **Swinging axes**: big pendulum axes from the ceiling – run through between swings or jump them. Hit = death.
- **Gargoyle fireballs**: stone gargoyles in the wall spit fireballs flying across the lane – jump them or stay low.
  Hit = death. Tell: the gargoyle's eyes / mouth glow before it spits.
- **Falling stones**: the ceiling cracks and stones drop. Tell: a **shadow** on the floor (and dust) before the drop.
  Hit = death.
- **Rhythmic floor spikes**: spikes pop up and down in a rhythm – run over while they're down or jump. Hit = death.
- All new hazards: shield / second life work as with any hazard; bots must handle them (BotHint like the others).

## 4. Chase moments (2–3 per track, ~10 s each)
- **Rolling giant boulder** behind you on your floor: you must **climb up** to a higher floor (cubes, chandeliers,
  mirrors) before it catches you.
- **Dark Mage spirit**: looks like the **Dark Mage skin, only much bigger**, flying behind you on an upper floor: you
  must **go down** to a lower floor before it catches you.
- Caught = **death** (shield / second life as usual). The way to escape must always be there in time (build the
  escape route into the chase stretch). Warning when it starts (rumble / spirit laugh sound + it appears from behind).
- Moving at normal speed only isn't enough to escape: the escape is changing floor.

## Notes for the builder
- Keep "castle only" (`Maps.CastleFullActive`). Update `Dev/CastleCheck` and BotSim castle; after the change check
  bot results don't collapse (Normal / Easy distances) and run TestSuite.
- Say if anything needs new networked fields (new builds).
