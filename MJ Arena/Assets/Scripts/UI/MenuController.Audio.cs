using System.Collections.Generic;
using Fusion;
using MJArena.Net;
using UnityEngine;

namespace MJArena.UI
{
    // Music and event sounds that follow the game state.
    public partial class MenuController
    {
        int lastAudioPhase = -1;
        readonly HashSet<PlayerRef> heardCrash = new HashSet<PlayerRef>();
        int heardCrashRun = -1;
        int lastCountdown = -1;
        float newBestAt = -1f;

        /// <summary>Whose music plays: online, a room host wearing a unique set in full gives everyone in the room its
        /// music; otherwise (and alone: practice, bot match, menus) your own set's, if you wear one in full.</summary>
        static MusicSet RoomMusicSet(MatchState ms)
        {
            var host = HostSet(ms);
            return host != MusicSet.Normal ? host : SetOf(Cosmetics.Mine);
        }

        /// <summary>The unique set the room host wears in full (Normal if none, or not in a room).</summary>
        static MusicSet HostSet(MatchState ms)
        {
            if (ms == null || ms.Object == null || !ms.Object.IsValid) return MusicSet.Normal;
            foreach (var np in NetPlayer.All)
            {
                if (np == null || np.Object == null || !np.Object.IsValid || np.IsBot || np.Owner != ms.Host) continue;
                return SetOf(np.Look);
            }
            return MusicSet.Normal;
        }

        static MusicSet SetOf(Look look)
        {
            var set = Cosmetics.FullSet(look);
            return set == Cosmetics.SecretSet.DarkMage ? MusicSet.DarkMage : (set == Cosmetics.SecretSet.Spartan ? MusicSet.Spartan : MusicSet.Normal);
        }

        void UpdateAudio()
        {
            bool practice = game.Status == MultiplayerGame.State.Practice;
            var ms = game.Status == MultiplayerGame.State.InRoom ? MatchState.Instance : null;
            var bm = game.Status == MultiplayerGame.State.BotMatch ? game.Bots : null;
            bool inGame = practice || (ms != null && ms.Phase != MatchPhase.Waiting) || bm != null;
            // your runner stands on the track behind the menus: show it only once a game is on
            if (game.runner != null)
            {
                var vis = game.runner.GetComponentInChildren<StickmanVisual>();
                if (vis != null) vis.Hidden = !inGame;
            }
            var set = RoomMusicSet(ms);
            // DARK MAGE CASTLE: its music for everyone, unless a host in a full unique set brings theirs
            if (inGame && Maps.CastleActive && HostSet(ms) == MusicSet.Normal) set = MusicSet.DarkMage;
            // SPARTA: its war-drum track, growing with distance (drums 800 m, horns 1400 m, the choir on the straight)
            if (inGame && Maps.SpartaActive && HostSet(ms) == MusicSet.Normal)
            {
                set = MusicSet.SpartaMap;
                float d = game.runner != null ? game.runner.Distance : 0f;
                bool straight = game.level != null && game.level.OnStraight(d);
                AudioManager.LayerTargets[0] = Maps.ActiveSprint || d >= 800f ? 1f : 0f;
                AudioManager.LayerTargets[1] = Maps.ActiveSprint || d >= 1400f ? 1f : 0f;
                AudioManager.LayerTargets[2] = straight ? 1f : 0f;
            }
            // only a host's set is shared; your own set's sounds come from your look. A bot match is your own room:
            // your full set is the host's, so the bots crossing the line sound like it too
            AudioManager.RoomSet = bm != null ? SetOf(Cosmetics.Mine) : HostSet(ms);
            var r = game.runner;
            bool sprint = inGame && r != null && r.IsRunning && game.level != null && game.level.OnStraight(r.Distance);
            AudioManager.SetMusic(!inGame ? (current == ScreenId.Customize ? Music.Customize : Music.Menu) : (sprint ? Music.Sprint : Music.Game), set);

            int countdown = -1;
            if (practice && game.Practice == MultiplayerGame.PracticePhase.Countdown) countdown = Mathf.CeilToInt(game.PracticeCountdownLeft);
            else if (ms != null && ms.Phase == MatchPhase.Countdown) countdown = Mathf.CeilToInt(ms.SecondsLeft);
            else if (bm != null && bm.CurrentPhase == BotMatch.Phase.Countdown) countdown = Mathf.CeilToInt(bm.SecondsLeft);
            int goStyle = ms != null ? RoomGoStyle() : Cosmetics.Mine[CosmeticSlot.Go];
            bool runes = Cosmetics.IsDarkMage(CosmeticSlot.Go, goStyle);
            bool shields = Cosmetics.IsSpartan(CosmeticSlot.Go, goStyle);
            // DARK MAGE: a rune bell; SPARTAN: one "THIS... IS..." over the whole 3 s (from the first beat), "SPARTA!" at the start
            if (countdown > 0 && countdown != lastCountdown)
            {
                if (!shields) AudioManager.Play(runes ? Sfx.DmRune : Sfx.Tick);
                else if (countdown == 3 || (lastCountdown <= 0 && countdown < 3)) AudioManager.Play(AudioManager.Has(Sfx.SpThisIs) ? Sfx.SpThisIs : Sfx.SpCountThis);
            }
            lastCountdown = countdown;

            // other players crashing: everyone hears it (a bit quieter and lower than your own crash)
            if (ms != null && (ms.Phase == MatchPhase.Running || ms.Phase == MatchPhase.Countdown))
            {
                if (heardCrashRun != ms.RunNumber) { heardCrash.Clear(); heardCrashRun = ms.RunNumber; }
                foreach (var np in NetPlayer.All)
                {
                    if (np == null || np == NetPlayer.Local || np.Object == null || !np.Object.IsValid) continue;
                    if (!np.Dead || np.RunId != ms.RunNumber || heardCrash.Contains(np.Owner)) continue;
                    heardCrash.Add(np.Owner);
                    // the host's own bots run here: their runner already played its crash
                    if (np.OwnRunner != null) continue;
                    AudioManager.Play(Sfx.Crash, 0.6f, Random.Range(0.85f, 0.95f));
                }
            }

            // a sound for each new phase; online, the countdown counts as over when the shared timer runs out
            var matchPhase = ms == null ? MatchPhase.Waiting : (ms.Phase == MatchPhase.Countdown && ms.SecondsLeft <= 0f ? MatchPhase.Running : ms.Phase);
            int phase = practice ? 100 + (int)game.Practice
                      : ms != null ? 200 + (int)matchPhase
                      : bm != null ? 1000 + bm.RunNumber * 10 + (int)bm.CurrentPhase   // every bot match run starts afresh
                      : 0;
            if (phase != lastAudioPhase)
            {
                bool go = practice ? game.Practice == MultiplayerGame.PracticePhase.Running
                        : ms != null ? matchPhase == MatchPhase.Running
                        : bm != null && bm.CurrentPhase == BotMatch.Phase.Running;
                bool runResults = (ms != null && matchPhase == MatchPhase.RunResults) || (bm != null && bm.CurrentPhase == BotMatch.Phase.RunResults);
                bool matchOver = (ms != null && matchPhase == MatchPhase.MatchOver) || (bm != null && bm.CurrentPhase == BotMatch.Phase.MatchOver);
                if (go) { if (!runes && !shields) AudioManager.Play(Sfx.Go); }   // the unique sets' GO makes its own sound
                else if (runResults) AudioManager.Play(Sfx.RunResults);
                else if (matchOver && !AudioManager.PlayVictory(set)) AudioManager.Play(Sfx.Winner);
                else if (practice && game.Practice == MultiplayerGame.PracticePhase.Crashed && game.PracticeNewBest) newBestAt = Time.time + 0.8f;
                lastAudioPhase = phase;
            }
            if (newBestAt > 0f && Time.time >= newBestAt)
            {
                newBestAt = -1f;
                if (practice) AudioManager.Play(Sfx.NewBest);
            }
        }
    }
}
