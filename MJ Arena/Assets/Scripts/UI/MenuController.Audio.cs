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

        /// <summary>Whose music plays: online, a room host wearing a unique set's TOP gives everyone in the room its
        /// music; otherwise (and alone: practice, bot match, menus) your own set's, if you wear one.</summary>
        static MusicSet RoomMusicSet(MatchState ms)
        {
            if (ms != null && ms.Object != null && ms.Object.IsValid)
                foreach (var np in NetPlayer.All)
                {
                    if (np == null || np.Object == null || !np.Object.IsValid || np.IsBot || np.Owner != ms.Host) continue;
                    var host = SetOf(np.Look[CosmeticSlot.Top]);
                    if (host != MusicSet.Normal) return host;
                    break;
                }
            return SetOf(Cosmetics.Mine[CosmeticSlot.Top]);
        }

        static MusicSet SetOf(int top)
        {
            if (Cosmetics.IsDarkMage(CosmeticSlot.Top, top)) return MusicSet.DarkMage;
            if (Cosmetics.IsSpartan(CosmeticSlot.Top, top)) return MusicSet.Spartan;
            return MusicSet.Normal;
        }

        void UpdateAudio()
        {
            bool practice = game.Status == MultiplayerGame.State.Practice;
            var ms = game.Status == MultiplayerGame.State.InRoom ? MatchState.Instance : null;
            var bm = game.Status == MultiplayerGame.State.BotMatch ? game.Bots : null;
            bool inGame = practice || (ms != null && ms.Phase != MatchPhase.Waiting) || bm != null;
            var set = RoomMusicSet(ms);
            var r = game.runner;
            bool sprint = inGame && r != null && r.IsRunning && game.level != null && game.level.OnStraight(r.Distance);
            AudioManager.SetMusic(!inGame ? Music.Menu : (sprint ? Music.Sprint : Music.Game), set);

            int countdown = -1;
            if (practice && game.Practice == MultiplayerGame.PracticePhase.Countdown) countdown = Mathf.CeilToInt(game.PracticeCountdownLeft);
            else if (ms != null && ms.Phase == MatchPhase.Countdown) countdown = Mathf.CeilToInt(ms.SecondsLeft);
            else if (bm != null && bm.CurrentPhase == BotMatch.Phase.Countdown) countdown = Mathf.CeilToInt(bm.SecondsLeft);
            bool runes = Cosmetics.IsDarkMage(CosmeticSlot.Go, Cosmetics.Mine[CosmeticSlot.Go]);
            bool shields = Cosmetics.IsSpartan(CosmeticSlot.Go, Cosmetics.Mine[CosmeticSlot.Go]);
            if (countdown > 0 && countdown != lastCountdown) AudioManager.Play(runes ? Sfx.DmRune : (shields ? Sfx.SpClang : Sfx.Tick));   // DARK MAGE: a rune bell, SPARTAN: a shield clang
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
                if (go) AudioManager.Play(Sfx.Go);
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
