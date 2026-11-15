# Unique sets (Dark Mage, Spartan) – extra rules

Agreed with the developer on 2026-11-02. Applies only to the unique secret sets (DARK MAGE, SPARTAN), not to the
ten normal styles per slot. See `docs/design/DARK_MAGE_PLAN.md` and `docs/design/SPARTAN_PLAN.md` for the sets themselves.

## 1. Own slip animation on their soap
When a rival steps on a unique set's soap object, they slip with that set's own animation (still the same 1 s stun,
same rules – only the look changes; ghosts online show it too, so it travels with the slip / stun state).
The developer didn't pick from the options yet; proposed (change if they say otherwise):
- **Dark Mage (spell book): curse.** The book flips open, dark-blue pages fly out, swirl around the runner, lift him
  and turn him upside down in the air, then drop him on the ground.
- **Spartan (upside-down shield): shield surfing.** The runner jumps onto the shield and slides on it like a sled
  with sparks flying from under it, then falls on his back.
- The normal soaps (banana, poop, oil...) keep the current slip animation.

## 1b. Own waiting animation in the room
- On the room's player cards (`UIStickman`, which already moves while waiting – backlog 9), a player wearing a
  unique set gets that set's own idle animation instead of the normal one; everyone else keeps the normal ones.
- Proposed (change if the developer says otherwise):
  - **Dark Mage:** floats a little above the ground, a small dark-blue flame dancing between his hands, robe swaying.
  - **Spartan:** stands guard, raises the spear in a salute and stamps the shield on the ground; the crest waves.
- Trigger (assumed): the player wears that set's TOP (robe / cuirass); ask if it should need the whole set.

## 1c. Dark Mage trail grows with speed
- The faster the runner, the **more flames** the black-flame trail gives off (emission rises with speed).
- Today the trail only gets **longer** with speed; it must also get **taller**, as a triangle: tall at the body
  (up to about the runner's full height at top speed), narrowing to a point at the far end. Slow = a short low
  wedge, fast (speed boost, top speed) = a long tall flame triangle.
- Same on ghosts and in the customize preview (the preview runs at a fixed speed: use a mid-high value so it shows).

## 1d. Unique background music for everyone
- Each unique set has its own background music (menu/room, race, final sprint, victory jingle).
- It is heard by **all players**: online, when the **room host** wears the set, everyone in the room hears that set's
  music (same host-priority rule as the GO countdown, read from the host's `NetPlayer.LookCode`). Alone (practice,
  bot match) you hear your own set's music.
- Assumed trigger: wearing the set's TOP (as for the room animation); the developer may ask for "unlocked" instead.

## 2. Host's GO countdown for the whole room
- Online: if the **room host's GO style is DARK MAGE or SPARTAN**, everyone in the room sees the host's 3-2-1-GO
  instead of their own GO style (host priority).
- If the host has a normal GO style, everyone keeps seeing their own GO style, as now.
- No new networked field needed: the host's `NetPlayer.LookCode` already carries their GO style; read it from the
  host's NetPlayer (`MatchState.Host`). Bot match / practice: you are the host, so your own style as always.

## Dark Mage – decided (2026-11-02, replaces the proposals above for Dark Mage)
- **Slip on the spell book:** the rival turns into a neon **frog** for the 1 s stun (hops once, croak), then back into
  a stickman. Ghosts online show the frog too.
- **Room waiting animation:** stands reading an open spell book; pages flip now and then and **magic words**
  (glowing rune-letters, not sparks) rise out of the book and fade.
- **Music (heard by everyone when the host wears it):** calm, dark music with the **crackle of smouldering flames**
  under it (low drones / soft dark pad, quiet; the race track a little more driving but still calm and dark).
  Tracks: menu/room, race, customize, final sprint, victory jingle.
- **Trigger for the music, the set's sounds and the room animation:** wearing the **whole DARK MAGE SET**
  (every Dark Mage piece on), not just the robe.
- **GO countdown (3-2-1-GO):** during 3-2-1 a **particle system of smouldering dark flames covers the whole screen**,
  with a **burning / crackling sound**. On **GO** the player's Dark Mage **blows the flames away to the right**
  (a gust from the runner: the flames stream off the right edge of the screen and go out), then the race starts.
  Seen by everyone in the room when the host wears the set (host-priority rule above); each player's screen shows
  the host's mage blowing.
- **Shield:** not a ring but a **whirlwind of dark flames spinning around the player** (flame particles orbiting the
  body, rising as they turn). With 2–3 shield layers the whirl gets wider and denser (one more orbit per layer);
  a hit blows the outer orbit apart in a burst of flames.
- **More Dark Mage sounds** (when the whole set is worn): jump = soft magic whoosh, land = muffled flame puff,
  crash = dark burst with an echoing choir, finish / victory = a spell bell + a dark chord, unlock (XS777) = a
  mysterious dark fanfare.
- **Customize hint** under the DARK MAGE SET button: "Full set: own music, room animation & GO" (same for Spartan).
