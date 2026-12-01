using UnityEngine;

namespace MJArena.Net
{
    // Counts the local player's statistics (PlayerStats) in every mode: practice, bot match, online.
    // Only `runner` - your own runner - is watched; bots and other players' ghosts are never counted.
    // Runs are followed from the runner itself (set off -> crashed / finished / stopped / reset), places and
    // matches from whoever runs the race (BotMatch here, MatchState online), soap hits in Soap.cs.
    public partial class MultiplayerGame
    {
        bool statsRunOn;
        float statsRunStart, statsRunMeters;
        LevelGenerator.TrackKind statsRunKind;
        int statsBoxes;
        bool statsCrashed;
        // last phase seen, so each results / match-over card is counted once
        BotMatch statsBots;
        BotMatch.Phase statsBotPhase;
        MatchPhase statsNetPhase = MatchPhase.Waiting;

        void HookStats()
        {
            runner.Died += OnStatsDied;
            runner.BoxTaken += OnStatsBox;
            runner.Stunned += OnStatsStunned;
        }

        void UnhookStats()
        {
            if (runner != null)
            {
                runner.Died -= OnStatsDied;
                runner.BoxTaken -= OnStatsBox;
                runner.Stunned -= OnStatsStunned;
            }
            PlayerStats.Save();
        }

        void OnApplicationPause(bool paused) { if (paused) PlayerStats.Save(); }
        void OnApplicationQuit() { PlayerStats.Save(); }

        bool StatsCount { get { return PlayerStats.Counting && (Status == State.Practice || Status == State.BotMatch || Status == State.InRoom); } }

        void OnStatsDied(string reason)
        {
            // "finish" is practice's own end card, not a crash; a SECOND LIFE save never gets here
            if (!statsRunOn || !StatsCount || reason == "finish" || runner.Finished) return;
            statsCrashed = true;
        }

        void OnStatsBox(BoxEffect e)
        {
            if (!statsRunOn || !StatsCount) return;
            if (e == BoxEffect.Lightning) { PlayerStats.Mine.lightningCast++; PlayerStats.Changed(); }
        }

        void OnStatsStunned(StunKind k)
        {
            if (!statsRunOn || !StatsCount) return;
            var s = PlayerStats.Mine;
            if (k == StunKind.Zapped) s.lightningTaken++;
            else if (k == StunKind.Cursed && runner.CursedByBook) return;   // a castle magic book, not a rival's soap
            else if (k == StunKind.Slipped || k == StunKind.Cursed || k == StunKind.Surfed) s.soapSlips++;
            else return;   // a jolt from a strike nearby isn't a hit
            PlayerStats.Changed();
        }

        /// <summary>Every frame, before anything else in Update.</summary>
        void UpdateStats()
        {
            if (runner == null) return;
            if (!PlayerStats.Counting) { statsRunOn = false; return; }
            // left mid-run (back to the menu): the metres run so far still count
            if (!StatsCount) { if (statsRunOn) EndStatsRun(); return; }

            // a run starts when your runner sets off
            if (!statsRunOn && runner.IsRunning && !runner.IsDead && !runner.Finished)
            {
                statsRunOn = true;
                statsRunStart = Time.time;
                statsRunMeters = 0f;
                statsRunKind = level.Kind;
                statsBoxes = runner.BoxesTaken;
                statsCrashed = false;
                PlayerStats.LastRunNote = "";
                XpAward.Clear();
                CoinAward.Clear();
            }
            if (statsRunOn)
            {
                if (!runner.IsDead) statsRunMeters = Mathf.Max(statsRunMeters, Mathf.Min(runner.Distance, level.FinishDistance));
                // boxes from the runner's own count (a FREEZE taken by a shield fires no BoxTaken, but it was opened)
                if (runner.BoxesTaken > statsBoxes) { PlayerStats.Mine.boxesOpened += runner.BoxesTaken - statsBoxes; PlayerStats.Changed(); }
                statsBoxes = runner.BoxesTaken;
                // over: crashed, stopped after the line, frozen as the winner, or reset (retry / leave)
                if (!runner.IsRunning || runner.IsDead) EndStatsRun();
            }

            UpdateStatsPlaces();
        }

        void EndStatsRun()
        {
            statsRunOn = false;
            var s = PlayerStats.Mine;
            bool finished = runner.Finished;
            float meters = finished ? level.FinishDistance : statsRunMeters;
            s.runs++;
            s.totalMeters += meters;
            s.playSeconds += Mathf.Max(0f, Time.time - statsRunStart);
            if (statsCrashed) s.crashes++;
            if (finished) s.finishes++;
            string note = "";
            if (statsRunKind == LevelGenerator.TrackKind.Normal && meters > s.bestDistance + 0.5f)
            {
                if (s.bestDistance > 0f) note = "NEW BEST DISTANCE!";
                s.bestDistance = meters;
            }
            if (statsRunKind == LevelGenerator.TrackKind.Normal && finished)
            {
                float t = runner.CrossTime - statsRunStart;
                if (t > 0f && (s.bestFullSeconds <= 0f || t < s.bestFullSeconds))
                {
                    note = s.bestFullSeconds > 0f ? "NEW BEST 2.5 KM TIME!" : "FIRST 2.5 KM FINISH!";
                    s.bestFullSeconds = t;
                }
            }
            if (statsRunKind == LevelGenerator.TrackKind.Sprint && finished)
            {
                float t = runner.CrossTime - statsRunStart;
                if (t > 0f && (s.bestSprintSeconds <= 0f || t < s.bestSprintSeconds))
                {
                    if (s.bestSprintSeconds > 0f) note = "NEW BEST SPRINT TIME!";
                    s.bestSprintSeconds = t;
                }
            }
            PlayerStats.AddNote(note);
            PlayerStats.Changed();
            PlayerStats.Save();
            CheckAchievements();   // (distance, boxes, lightning, soap)
        }

        /// <summary>Places and whole matches, once per results card.</summary>
        void UpdateStatsPlaces()
        {
            if (Status == State.BotMatch && Bots != null)
            {
                if (statsBots != Bots) { statsBots = Bots; statsBotPhase = Bots.CurrentPhase; }
                var phase = Bots.CurrentPhase;
                if (phase != statsBotPhase)
                {
                    if (phase == BotMatch.Phase.RunResults && Bots.Players.Count >= 2)
                    {
                        CountPlace(Bots.Me.RunPlace, Bots.Me.RunPoints);
                        BotRunXp(Bots);
                        Economy.RunPlace(Bots.Me.RunPlace);
                    }
                    if (phase == BotMatch.Phase.MatchOver)
                    {
                        CountMatch(false, Bots.Winner == Bots.Me);
                        MatchXp(false, Bots.Winner == Bots.Me, Bots.FastestRunner == Bots.Me);
                        if (Bots.Winner == Bots.Me) Economy.MatchWin();
                        CheckAchievements();
                    }
                    statsBotPhase = phase;
                }
                return;
            }
            statsBots = null;

            var ms = MatchState.Instance;
            if (Status != State.InRoom || ms == null || net == null) { statsNetPhase = MatchPhase.Waiting; return; }
            var p = ms.Phase;
            if (p != statsNetPhase)
            {
                int place, points;
                if (p == MatchPhase.RunResults && ms.RunPlaces.Count >= 2 && ms.RunPlaces.TryGet(net.LocalPlayer, out place) && place > 0)
                {
                    CountPlace(place, ms.RunPoints.TryGet(net.LocalPlayer, out points) ? points : 0);
                    if (place == 1 && PlayerStats.Counting) { PlayerStats.Mine.onlineRunWins++; PlayerStats.Save(); }
                    OnlineRunXp(ms, points);
                    Economy.RunPlace(place);
                    CheckAchievements();
                }
                if (p == MatchPhase.MatchOver && ms.IsParticipant(net.LocalPlayer))
                {
                    CountMatch(true, ms.Winner == net.LocalPlayer);
                    MatchXp(true, ms.Winner == net.LocalPlayer, ms.FastestRunTime > 0f && ms.FastestRunner == net.LocalPlayer);
                    if (ms.Winner == net.LocalPlayer) Economy.MatchWin();
                    CheckAchievements();
                    RankedMatchOver(ms);
                }
                statsNetPhase = p;
            }
        }

        /// <summary>Achievements reached (Economy): kept for the main menu's popup.</summary>
        public static string PendingAchievements = "";

        static void CheckAchievements()
        {
            string got = Economy.CheckAchievements();
            if (got.Length > 0) PendingAchievements = PendingAchievements.Length > 0 ? PendingAchievements + "\n" + got : got;
        }

        static void CountPlace(int place, int points)
        {
            if (!PlayerStats.Counting || place <= 0) return;
            var s = PlayerStats.Mine;
            s.raceRuns++;
            s.totalPoints += Mathf.Max(0, points);
            if (place == 1) { s.runWins++; PlayerStats.AddNote("+1 WIN"); }
            if (place <= 3) s.podiums++;
            PlayerStats.Changed();
            PlayerStats.Save();
        }

        static void CountMatch(bool online, bool won)
        {
            if (!PlayerStats.Counting) return;
            var s = PlayerStats.Mine;
            if (online) { s.onlineMatches++; if (won) s.onlineMatchWins++; }
            else { s.botMatches++; if (won) s.botMatchWins++; }
            PlayerStats.Changed();
            PlayerStats.Save();
        }
    }
}
