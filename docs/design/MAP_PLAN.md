# Maps – plan (decided with the developer 2026-11-02)

## Map selection
- Wherever a match is set up and the track kind is picked (CREATE room, BOT MATCH setup, PRACTICE), tapping the
  track label (SPRINT 1 KM / 2.5 KM) opens a **map window**: a card per map with a neon **icon** and the **name**;
  tapping a card picks the map and closes the window. The chosen map's name then shows on the label.
- **For now only SPRINT has a choice.** 2.5 km maps come later (keep the window generic so they can be added).
- Current maps get names: **NEON DASH** (the current 1 km sprint, default) and **NEON GAUNTLET** (the current 2.5 km
  track, the only full-track map for now).
- New sprint map: **DARK MAGE CASTLE** – available to **everyone** (not locked behind XS777).
- **Who picks:** online the room creator (host) – everyone in the room runs that map; bot match and practice: you.
  The map must travel with the room (e.g. a new networked field on `MatchState` + session property, like
  `TrackMode`): new builds. Assumed: the tie-break sprint of a 2.5 km match runs on NEON DASH; a sprint room's
  tie-break uses the room's map.

## DARK MAGE CASTLE (sprint, 1 km)
- **Visuals only**: same sprint rules (flat run, boxes every 25 m, same distances, colliders and timings as NEON DASH).
  No new obstacles for now.
- Keep the glowing neon vibe of the game, in Dark Mage colours (dark blue / violet with light-blue glowing edges).
- **Floor of bricks** (neon brick outlines).
- **Ceiling** that rises and dips along the run, so it feels like running through castle halls – purely visual: it
  must never come down into the jump space (no collider, always above the highest jump + a margin), the runner can't
  hit it.
- **Background** that sets the castle mood without hurting readability (dim, behind everything, low contrast near the
  running lane), with these hung on the background and the ceiling:
  - torches with flickering dark-blue flames,
  - Gothic window arches showing the moon and stars,
  - Dark Mage banners and stone columns holding up the ceiling,
  - chandeliers on chains hanging from the ceiling (swaying gently, decoration only, never fall).
- **Music:** the Dark Mage background music plays on this map (everyone in the room). A unique set's music (host
  wearing a full unique set, per `docs/design/UNIQUE_SETS_PLAN.md`) overrides it.
- Customize styles: boxes, trails, effects keep the players' own styles as on any map (no new obstacles here).
