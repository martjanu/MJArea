# SPARTA (THE HOT GATES) – map plan

The developer approved the full spec (v1) on 2026-11-05; it is in `docs/design/SPARTA_MAP_SPEC.md`. These decisions from
2026-11-07 come on top of it, and where the two differ, these win:

- **Available to everyone** (like DARK MAGE CASTLE), not locked behind the Spartan set code.
- **Music: as in the spec** (the developer went back to it; the earlier "film 300 style" note is dropped): a new,
  original ~128 BPM epic war-drum track that fits the map's look and its rhythm:
  - deep taiko-style drums, low brass horns, a lyre motif, a dark synth bass;
  - the shield march locked to the beat (2 beats per step), with the spear hedges and vents on the same clock;
  - layers rise with distance: drums from 800 m, horns from 1400 m, choir "hey" shouts on the finale straight;
  - the sprint map uses the same track;
  - a host's full unique set (e.g. Spartan) still overrides it, as on every map.
- **"Aspis" spare shield stays** (+1 shield layer, at most 2 per run, never in the last 500 m).
- **Difficulty: the same as DARK MAGE CASTLE**: Normal bots ~750 m mean, Easy run winners ~635 m, and HARD bot-match
  bots that always finish, as on the castle.
- Assumed: the tie-break sprint of a SPARTA 2.5 km match runs on SPARTA sprint, as the castle's does.
- Rollout as in the spec: PRACTICE only first, then everywhere once the developer likes it and the bots are taught.
  Bump `NetVersion` when it goes online.
