using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace MJArena.Net
{
    // Spectating: who the camera follows and which part of the track stays built.
    public partial class MultiplayerGame
    {
        /// <summary>The player the camera follows while you spectate (the leader), or null.</summary>
        public NetPlayer Watched { get; private set; }
        public PlayerRef LocalPlayerRef { get { return net != null ? net.LocalPlayer : PlayerRef.None; } }

        public bool IsSpectating
        {
            get
            {
                var ms = MatchState.Instance;
                return ms != null && net != null && (runner.IsDead || runner.Finished || !ms.IsParticipant(net.LocalPlayer));
            }
        }

        /// <summary>
        /// Tells the level generator where everyone still running is, so the ground is built
        /// ahead of the leader and kept under the last player - not only around our own runner.
        /// </summary>
        void UpdateTrackRange(MatchState ms)
        {
            if (ms.Phase != MatchPhase.Running && ms.Phase != MatchPhase.Countdown) { level.ClearInterestRange(); return; }

            bool any = false;
            float lo = 0f, hi = 0f;
            bool meRunning = !runner.IsDead && ms.IsParticipant(net.LocalPlayer);
            if (meRunning) { lo = hi = runner.transform.position.x; any = true; }
            foreach (var np in NetPlayer.All)
            {
                if (np == null || np == NetPlayer.Local || np.Object == null || !np.Object.IsValid) continue;
                if (np.Dead || np.Hidden || !np.Running || np.RunId != ms.RunNumber) continue;
                float x = np.DisplayPosition.x;
                if (!any) { lo = hi = x; any = true; }
                else { lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x); }
            }
            if (!any) { level.ClearInterestRange(); return; }
            if (!level.IsMarathon) lo = Mathf.Max(lo, hi - 400f);   // don't keep an endless track behind a straggler (the marathon: keep it all - a pursuit spreads runners over km)
            level.SetInterestRange(lo, hi);
        }

        // Spectating: the camera locks onto one runner (the leader at first) and only switches when
        // you tap / click (next runner, by position) or when the one you watch crashes. It never
        // flips between runners on its own - that made the view jump about when they ran side by side.
        NetPlayer spectateTarget;
        /// <summary>How many runners you could switch between while spectating.</summary>
        public int SpectateChoices { get { return spectateList.Count; } }
        float spectateSince = -1f;
        readonly List<NetPlayer> spectateList = new List<NetPlayer>();

        void UpdateCamera(MatchState ms)
        {
            Transform target = runner.transform;
            bool spectating = IsSpectating && (ms.Phase == MatchPhase.Running || ms.Phase == MatchPhase.Countdown);
            if (spectating)
            {
                if (spectateSince < 0f) spectateSince = Time.time;
                spectateList.Clear();
                foreach (var np in NetPlayer.All)
                {
                    if (np == null || np == NetPlayer.Local || np.Object == null || !np.Object.IsValid) continue;
                    if (np.Dead || np.Hidden || np.Finished || np.RunId != ms.RunNumber) continue;
                    spectateList.Add(np);
                }
                spectateList.Sort((a, b) => b.DisplayPosition.x.CompareTo(a.DisplayPosition.x));   // leader first
                if (spectateList.Count > 0)
                {
                    int idx = spectateList.IndexOf(spectateTarget);
                    if (idx < 0) idx = 0;                                                             // nobody yet / they crashed: the leader
                    else if (Time.time - spectateSince > 0.6f && GameInput.SpectateTapThisFrame()) idx = (idx + 1) % spectateList.Count;
                    spectateTarget = spectateList[idx];
                    target = spectateTarget.DisplayTransform;
                }
            }
            else { spectateTarget = null; spectateSince = -1f; }

            // while watching someone, show the track the way THEY see it (their buttons, fallen platforms)
            NetPlayer watched = null;
            if (target != runner.transform)
                foreach (var np in NetPlayer.All)
                    if (np != null && np.DisplayTransform == target) { watched = np; break; }
            Watched = watched;
            if (watched != null) { var w = watched; TrackSwitch.Mirror = id => w.HasSwitch(id); }
            else TrackSwitch.Mirror = null;
            if (cameraFollow.target != target)
            {
                cameraFollow.target = target;
                cameraFollow.Snap();
            }
        }
    }
}
