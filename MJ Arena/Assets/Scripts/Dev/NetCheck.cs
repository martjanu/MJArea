#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using MJArena.Net;

namespace MJArena.Dev
{
    /// <summary>
    /// Editor-only multiplayer probe (editor = host, a build = the other player). Logs run phases, when each
    /// player starts, the distance gap between them, deaths, the outrun chase and the points per run.
    /// NetCheck.Begin(autopilot); read NetCheck.Report.
    /// </summary>
    public class NetCheck : MonoBehaviour
    {
        public static readonly StringBuilder Log = new StringBuilder();
        public static string Report { get { return Log.ToString(); } }

        MultiplayerGame G { get { return MultiplayerGame.Instance; } }
        MatchPhase lastPhase = (MatchPhase)(-1);
        int lastRun = -1;
        float runningSince = -1f, localStart = -1f, remoteStart = -1f, nextSample;
        bool localDeadLogged, remoteDeadLogged, chaseLogged, outranLogged;
        float maxGap, maxRawGap;
        int samples;

        public static void Begin(bool autopilot)
        {
            PlayerStats.Counting = false;   // test runs never go into the player's statistics
            Log.Length = 0;
            var old = FindFirstObjectByType<NetCheck>();
            if (old != null) Destroy(old.gameObject);
            var c = new GameObject("NetCheck").AddComponent<NetCheck>();
            if (autopilot) c.Autopilot();
        }

        void Autopilot()
        {
            var r = G.runner;
            var brain = r.GetComponent<BotBrain>();
            if (brain == null) brain = r.gameObject.AddComponent<BotBrain>();
            brain.Setup(r, G.level, BotDifficulty.Hard, 1f, 77);
            brain.perfect = true;
            brain.perfectSkipsBoxes = false;
            brain.greed = 1f;          // grab every box (to check box points online)
            r.isLocalPlayer = true;
            L("autopilot on (perfect, takes boxes)");
        }

        void L(string s) { Log.AppendLine(Time.time.ToString("0.00") + "  " + s); }

        NetPlayer Remote()
        {
            foreach (var np in NetPlayer.All)
                if (np != null && np != NetPlayer.Local && np.Object != null && np.Object.IsValid) return np;
            return null;
        }

        void Update()
        {
            var ms = MatchState.Instance;
            if (G == null || ms == null) return;
            var r = G.runner;
            var rem = Remote();

            if (ms.Phase != lastPhase || ms.RunNumber != lastRun)
            {
                if (lastPhase == MatchPhase.Running)
                    L("  gap summary: samples " + samples + ", max |local-remote| shown " + maxGap.ToString("0.00") + " m, raw network " + maxRawGap.ToString("0.00") + " m");
                L("phase " + ms.Phase + " run " + ms.RunNumber + (ms.Phase == MatchPhase.Countdown ? "" : ""));
                if (ms.Phase == MatchPhase.Countdown)
                {
                    localStart = remoteStart = -1f; localDeadLogged = remoteDeadLogged = chaseLogged = outranLogged = false;
                    maxGap = maxRawGap = 0f; samples = 0;
                }
                if (ms.Phase == MatchPhase.Running) runningSince = Time.time;
                if (ms.Phase == MatchPhase.RunResults || ms.Phase == MatchPhase.MatchOver)
                {
                    foreach (var kv in ms.Totals)
                    {
                        var np = NetPlayer.Find(kv.Key);
                        int pts, place;
                        ms.RunPoints.TryGet(kv.Key, out pts);
                        ms.RunPlaces.TryGet(kv.Key, out place);
                        L("  " + (np != null ? np.NickText : "?") + (np == NetPlayer.Local ? " (editor)" : " (build)") + ": place " + place + ", run +" + pts
                          + ", total " + kv.Value + (np != null ? ", death " + np.DeathDistance.ToString("0.0") + " m, outran " + np.Outran : ""));
                    }
                    if (ms.Phase == MatchPhase.MatchOver) L("  winner: " + (NetPlayer.Find(ms.Winner) != null ? NetPlayer.Find(ms.Winner).NickText : "?"));
                }
                lastPhase = ms.Phase; lastRun = ms.RunNumber;
            }

            if (ms.Phase == MatchPhase.Countdown || ms.Phase == MatchPhase.Running)
            {
                if (localStart < 0f && r.IsRunning) { localStart = Time.time; L("  editor runner started" + (ms.Phase == MatchPhase.Countdown ? " (on the countdown tick, before 'Running' arrived)" : "")); }
                if (remoteStart < 0f && rem != null && rem.RunId == ms.RunNumber && rem.Running)
                {
                    remoteStart = Time.time;
                    L("  build runner seen running" + (localStart >= 0f ? ", " + (remoteStart - localStart).ToString("0.000") + " s after editor (includes network delay)" : ""));
                }
            }

            if (ms.Phase == MatchPhase.Running)
            {
                if (!localDeadLogged && r.IsDead) { localDeadLogged = true; L("  editor runner died at " + r.Distance.ToString("0.0") + " m (run time " + (Time.time - runningSince).ToString("0.0") + " s)"); }
                if (rem != null && !remoteDeadLogged && rem.RunId == ms.RunNumber && rem.Dead)
                {
                    remoteDeadLogged = true;
                    L("  build runner died at " + rem.DeathDistance.ToString("0.0") + " m (run time " + (Time.time - runningSince).ToString("0.0") + " s)");
                }
                if (!chaseLogged && G.ChaseTarget >= 0f) { chaseLogged = true; L("  chase: last runner must beat " + G.ChaseTarget.ToString("0.0") + " m"); }
                if (!outranLogged && NetPlayer.Local != null && NetPlayer.Local.Outran) { outranLogged = true; L("  editor OUTRAN at " + r.Distance.ToString("0.0") + " m"); }

                // distance gap while both run
                if (rem != null && rem.Running && !rem.Dead && !r.IsDead && r.IsRunning && Time.time >= nextSample)
                {
                    nextSample = Time.time + 0.1f;
                    float shown = Mathf.Abs(r.transform.position.x - rem.DisplayPosition.x);
                    float raw = Mathf.Abs(r.transform.position.x - rem.transform.position.x);
                    maxGap = Mathf.Max(maxGap, shown); maxRawGap = Mathf.Max(maxRawGap, raw); samples++;
                    if (samples <= 3) L("  gap sample: shown " + shown.ToString("0.00") + " m, raw " + raw.ToString("0.00") + " m, rtt-ish lead " + (rem.DisplayPosition.x - rem.transform.position.x).ToString("0.00") + " m");
                }
            }

            if (r.BoxesTaken > 0 && Time.frameCount % 120 == 0 && ms.Phase == MatchPhase.Running)
                L("  editor boxes so far " + r.BoxesTaken + ", effect " + r.Effect);
        }
    }
}
#endif
