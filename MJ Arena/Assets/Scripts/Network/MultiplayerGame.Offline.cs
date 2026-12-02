using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace MJArena.Net
{
    // Offline modes: solo practice and bot matches.
    public partial class MultiplayerGame
    {
        // ---------- bot match (offline) ----------
        public BotMatch Bots { get; private set; }
        /// <summary>Set when a bot match ends: the menu goes back to the bot setup screen.</summary>
        public bool ReturnToBotSetup { get; set; }

        public static int SavedBotCount { get { return Mathf.Clamp(PlayerPrefs.GetInt(BotMatch.BotsKey, 5), 1, BotMatch.MaxBots); } }
        public static int SavedBotRuns { get { return Mathf.Clamp(PlayerPrefs.GetInt(BotMatch.RunsKey, 3), 1, MatchState.MaxRuns); } }
        public static BotDifficulty SavedBotDifficulty { get { return (BotDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(BotMatch.DiffKey, 1), 0, 2); } }
        public static bool SavedBotSprint { get { return PlayerPrefs.GetInt(BotMatch.SprintKey, 0) == 1; } }
        /// <summary>The bot match mode last used (ModeFull / ModeSprint / ModeMarathon; stored under the old sprint key).</summary>
        public static int SavedBotMode { get { return Mathf.Clamp(PlayerPrefs.GetInt(BotMatch.SprintKey, 0), ModeFull, ModeMarathon); } }

        public void StartBotMatch(int bots, int runs, BotDifficulty difficulty, bool sprint = false)
        {
            StartBotMatch(bots, runs, difficulty, sprint ? ModeSprint : ModeFull);
        }

        public void StartBotMatch(int bots, int runs, BotDifficulty difficulty, int mode)
        {
            if (Status != State.Offline) return;
            StopBrowsing();
            PlayerPrefs.SetInt(BotMatch.BotsKey, bots);
            PlayerPrefs.SetInt(BotMatch.RunsKey, runs);
            PlayerPrefs.SetInt(BotMatch.DiffKey, (int)difficulty);
            PlayerPrefs.SetInt(BotMatch.SprintKey, mode);
            PlayerPrefs.Save();
            Status = State.BotMatch;
            Bots = new BotMatch(this, bots, runs, difficulty, mode == ModeSprint, mode == ModeMarathon);
            Bots.Begin();
        }

        // ---------- solo practice ----------

        /// <summary>Single-player run: no room, no network, a new random track each time (or the 1 km straight).</summary>
        public void StartPractice(bool sprint = false) { StartPractice(sprint ? ModeSprint : ModeFull); }

        /// <summary>Practice in a mode (ModeFull / ModeSprint / ModeMarathon).</summary>
        public void StartPractice(int mode)
        {
            if (Status != State.Offline) return;
            StopBrowsing();
            Status = State.Practice;
            PracticeMode = mode;
            PracticeIsSprint = mode == ModeSprint;
            PracticeBest = PlayerPrefs.GetFloat(PracticeBestKeyOf(mode), 0f);   // seconds (0 = no time yet)
            RestartPractice();
        }

        /// <summary>Seconds since the start - frozen at the finish line (practice's score, both modes).</summary>
        public float PracticeTime
        {
            get
            {
                if (practiceRunStart < 0f) return 0f;
                return (practiceFinishTime >= 0f ? practiceFinishTime : Time.time) - practiceRunStart;
            }
        }
        float practiceRunStart = -1f, practiceFinishTime = -1f;

        public void RestartPractice()
        {
            if (Status != State.Practice) return;
            runner.ResetAt(SpawnPoint);
            runner.SetHidden(false);
            level.ResetTrack(UnityEngine.Random.Range(1, int.MaxValue), KindOf(PracticeMode),
                PracticeMode == ModeMarathon ? Maps.Galaxy : Maps.Choice(PracticeMode != ModeFull), true);   // (the marathon runs on the sprint maps)   // practice: the "more action" castle (docs/design/CASTLE_ACTION_PLAN.md)
            practiceRunStart = -1f;
            practiceFinishTime = -1f;
            cameraFollow.target = runner.transform;
            cameraFollow.Snap();
            Practice = PracticePhase.Countdown;
            practiceGoTime = Time.time + practiceCountdownSeconds;
            // the RETRY button must not stay selected (keyboard Space/Enter would "click" it again)
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            PracticeNewBest = false;
        }

        void UpdatePractice()
        {
            // safety: the runner must be alive and standing during the countdown
            if (Practice == PracticePhase.Countdown && runner.IsDead) runner.ResetAt(SpawnPoint);
            if (Practice == PracticePhase.Countdown && Time.time >= practiceGoTime)
            {
                Practice = PracticePhase.Running;
                runner.StartRunning();
                practiceRunStart = Time.time;
            }
            // safety: running phase but the runner never started (e.g. it was reset late)
            if (Practice == PracticePhase.Running && !runner.IsRunning && !runner.IsDead && !runner.Finished) runner.StartRunning();
            if (Practice == PracticePhase.Running && runner.Finished && practiceFinishTime < 0f) practiceFinishTime = runner.CrossTime;   // the clock stops at the line
            // the finish line in practice: a moment of dancing, then the end card (with the time)
            if (Practice == PracticePhase.Running && runner.Finished && !runner.IsRunning)
            {
                if (practiceFinishedAt < 0f) practiceFinishedAt = Time.time;
                else if (Time.time - practiceFinishedAt > 2.5f) { practiceFinishedAt = -1f; OnLocalDied("finish"); }
            }
            else practiceFinishedAt = -1f;
        }
        float practiceFinishedAt = -1f;
    }
}
