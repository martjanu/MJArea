# XP and levels – plan (decided with the developer 2026-11-02)

## Where XP comes from
- **Runs in online rooms and bot matches only. Practice gives no XP.**
- **Room weight** W = (humans in the run, you included) × 1 + (bots in the run) × 0.25.
- **XP for a run = W × (your run points / the winner's points)** – the winner gets exactly W, lower places
  proportionally less, the last one 0 (run points are the existing `MatchState.PointsFor`: last 0, next 2, +1 each,
  winner +2 extra).
  - Example (developer's): you + 1 human + 7 bots, you finish first → W = 2×1 + 7×0.25 = **3.75 XP**.
    Second place (8 of the winner's 10 points) → 3.0 XP.
  - More (real) players in the room → more XP for a good result; bots barely add any (no farming with 14 bots).
- **Match win:** +10 XP (online; bot match +5).
- **First won match of the day:** that match's XP ×2 (local calendar day).
- **Leaving mid-match:** you keep the XP of the runs already finished; no match-win or daily bonus.
- Assumption to confirm with the developer: a bot match uses the same formula with no extra ×0.5 (its bots already
  count only 0.25 each, so a 1 + 7-bot win gives 2.75 XP).
- XP has quarters: store it ×4 as an int (or a float) so nothing is lost; show it with at most one decimal.

## Levels
- **No level cap.** XP needed for the next level grows by 10: level 1 → 2 needs 20 XP, 2 → 3 needs 30,
  3 → 4 needs 40 … (n → n+1 needs 10 × (n + 1)); total to reach level L = 5 × (L × (L + 1) − 2).
- **A level gives only the number / badge** (no unlocks, no titles). Skin unlocks (backlog 3) stay separate.

## Where it shows
- **Results card:** "+X XP" after each run and the match, an XP bar filling up, "LEVEL UP!" when it happens.
- **Main menu:** level badge + XP bar next to the nickname chip.
- **Room cards:** the level next to every human's name (new networked field on `NetPlayer`, e.g. `Level` – new builds).
- **Name tags in the race:** the level next to the name above each runner (ghosts too).
- **Bots show no level** (just BOT).

## Saving
- Local (PlayerPrefs, with `PlayerStats` or its own key) for guests; part of Cloud Save once Sync (backlog 1) exists.
- Count only the local player's own results (like `PlayerStats`), never bots/ghosts; skip during Dev tests.
