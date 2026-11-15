# Dark Mage – plan

A secret themed set, agreed with the developer on 2026-11-01. Build it **after** backlog item 10 (the OBSTACLES tab:
box / GO / obstacle styles), because Dark Mage needs those slots.

## Unlock
- Saving the nickname **exactly `XS777`** (case-sensitive) unlocks Dark Mage, once and forever (PlayerPrefs flag,
  later part of Sync). Changing the nickname afterwards keeps it.
- On unlock: popup / toast **"DARK MAGE UNLOCKED!"**.
- Locked: the DARK MAGE options don't appear at all in Customize (it's a secret).

## In Customize
- Every slot below gets one extra option **DARK MAGE** (after the 10 normal ones), shown only once unlocked;
  it can be mixed with other styles.
- Plus one **"DARK MAGE SET"** button that puts on every Dark Mage piece at once.
- Not given to bots (`Cosmetics.Random` must never pick it). Other players online see it like any other style.

## Colours
Dark blue. On the dark background it needs contrast: dark-blue body with a light-blue glowing edge;
"black" flames are drawn black with a dark-blue glowing rim (pure black would be invisible).

## Pieces
| Slot | Dark Mage look |
|---|---|
| Hat | big mage hat (tall, wide brim, bent tip) |
| Top | mage robe down to the ground (covers the legs) |
| Pants | none (hidden by the robe) |
| Gloves | glowing hands (dark-blue magic flame) |
| Shoes | mage boots (pointed, curled toes) |
| Trail | black flames rising off the **whole body**, not just the hips |
| Shield | a flaming ring |
| Lightning | blue flames spiralling **up from the ground**, turning, with a gradient |
| Soap | an open spell book lying on the track, its pages flipping fast |
| Freeze | levitating in a yoga (lotus) pose instead of a block |
| Teleport | Milky Way: a galaxy swirl where you vanish / appear |
| Fog | **new FOG slot** (DEFAULT + DARK MAGE for now): the fog's edge burns with dark flames |
| Boxes | spell books |
| GO | the countdown / GO in flaming runes |
| Obstacles | whole theme: spikes are small dark flames; saws, platforms and the rest dark blue / violet. Shapes and positions unchanged (fair for everyone). |

## Confirmed with the developer
- Contrast: dark-blue body with a light-blue glowing edge; black flames with a blue rim.
- Bots never get Dark Mage pieces.
- The new FOG slot goes on the EFFECTS tab: DEFAULT + DARK MAGE for now (more styles later, default + 9).
- **New sounds** for the Dark Mage effects (numpy-generated like the others; add to `Sfx` + `SfxFiles` + `SfxGain`
  together): flame lightning, spell-book pages, galaxy teleport, flaming shield break, levitate freeze, flame fog,
  spell-book box opening, rune GO countdown. Played only when the Dark Mage style is the one in use.

## Technical note
- `Look` packs 4 bits per slot in a long: style 11 (DARK MAGE) still fits in 4 bits; adding the FOG slot (and the
  OBSTACLES tab slots) must stay within 16 slots × 4 bits = 64 bits.
