# MJ Arena – backlog

Work planned for later, roughly in the order it makes sense to do it. Added 2026-11-01.

## 1. Sync (cloud save + account)
Progress survives a reinstall or a new phone.
- Unity Gaming Services: **Authentication** (anonymous account on first launch, linked later to **Google Play Games** on Android and **Game Center / Sign in with Apple** on iOS) + **Cloud Save**.
- Save: nickname, outfit + effect styles (`Cosmetics.Mine`), practice bests, and later XP / unlocks / stats.
- Conflicts: newest save wins.
- Settings: "Link Google / Apple account" button.
- Setup outside the code: Unity Dashboard project (Authentication + Cloud Save), Play Console (Play Games Services, OAuth, SHA-1), Apple Developer (Game Center / Sign in with Apple), privacy policy, Data safety / App Privacy forms.
- Cost: Authentication free; Cloud Save free up to 1M writes + 1M reads + 5 GiB a month.
- Can start before the store accounts exist: anonymous account + Cloud Save first, Google/Apple sign-in once the accounts are there.

## 2. XP system
- XP for runs (distance, place, wins), bot matches and online matches; levels with an XP bar.
- Decide: how much XP per action, level curve, what a level-up gives (skins, see 3).
- Show: results card (+XP), level on the main menu and the room's player cards.

## 3. Skin unlock
- Today every style is free. Lock some behind levels / achievements (e.g. "win 10 online runs").
- Customize screen: locked styles shown with a lock and how to get them.
- Bots keep random styles (locks don't apply to them).

## 4. Skin rarity
- Rarity tiers (e.g. Common / Rare / Epic / Legendary) with a colour on the style name and maybe a glow.
- Ties in with unlocks (rarer = harder to get).

## 5. Statistics tracking
- Per player: runs, wins, podiums, best distance, best sprint time, km run, boxes opened, lightning hits, soap slips...
- A STATS screen; feeds XP and unlock goals; saved with Sync.

## 6. Public server
- To be defined: quick play into public rooms (join a game without a code), always-on public rooms, and/or our own dedicated server.
- Note: Photon Fusion is free up to 100 concurrent online players (launch plan); 500 CCU is $125/month.
- Before release: a version check so old and new builds never meet in one room ("Update required").

## 7. Settings during a game - DONE 2026-11-02
- Open Settings (sound, music, etc.) from the match / practice HUD without leaving the run.

## 8. New outfits: Spartan and Dark Mage
- Two full themed outfits across the CHARACTER slots (helmet with crest, chest armour, sandals, shield-arm look / dark hood, robe, glowing hands, purple trail...).
- Decide: separate styles in each slot, or a one-click "set" that picks them all.

## 9. Room: waiting animation - DONE 2026-11-02
- The stickmen on the room's player cards move while waiting (idle bob, wave, stretch, dance when READY).

## 10. Style options for more things - DONE 2026-11-02 (OBSTACLES tab, own screen only)
- **Box styles:** how the mystery boxes look.
- **GO styles:** the start countdown / GO.
- **Obstacle styles:** themes for spikes, saws, platforms...
- Decide: a player choice (Customize) or a track theme everyone sees the same.

## Bugs
- ~~**Double sound when hosting:**~~ fixed 2026-11-02 (the host's own bots played their crash twice).
- **Second life + jump orb:** jump on an orb (ring), fall and die, get revived by SECOND LIFE - after the revive you can't jump. Not reproducible on 2026-11-02 (orb chain, ceiling-spike orb and pink orb all jump fine after the revive); watch for it in the next build.
