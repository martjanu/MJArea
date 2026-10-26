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

        public void StartBotMatch(int bots, int runs, BotDifficulty difficulty)
        {
            if (Status != State.Offline) return;
            StopBrowsing();
            PlayerPrefs.SetInt(BotMatch.BotsKey, bots);
            PlayerPrefs.SetInt(BotMatch.RunsKey, runs);
            PlayerPrefs.SetInt(BotMatch.DiffKey, (int)difficulty);
            PlayerPrefs.Save();
            Status = State.BotMatch;
            Bots = new BotMatch(this, bots, runs, difficulty);
            Bots.Begin();
        }

        // ---------- solo practice ----------

        /// <summary>Single-player test run: no room, no network, endless random track.</summary>
        public void StartPractice()
        {
            if (Status != State.Offline) return;
            StopBrowsing();
            Status = State.Practice;
            PracticeBest = PlayerPrefs.GetFloat(PracticeBestKey, 0f);
            RestartPractice();
        }

        public void RestartPractice()
        {
            if (Status != State.Practice) return;
            runner.ResetAt(SpawnPoint);
            runner.SetHidden(false);
            level.ResetTrack(UnityEngine.Random.Range(1, int.MaxValue));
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
            }
            // safety: running phase but the runner never started (e.g. it was reset late)
            if (Practice == PracticePhase.Running && !runner.IsRunning && !runner.IsDead && !runner.Finished) runner.StartRunning();
            // the finish line in practice: a moment of dancing, then the end card (3 km is the best there is)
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
