using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace MJArena.Net
{
    // MARATHON 10 KM in an online room: the pursuit start (the last run of 2+). Everyone sets off as far behind the
    // leader as their total time is; until then they wait in a queue behind the line and shuffle up as others go,
    // the next one reaching the line just in time. A starting pistol for every runner setting off.
    public partial class MultiplayerGame
    {
        readonly HashSet<PlayerRef> pursuitStarted = new HashSet<PlayerRef>();

        /// <summary>May this player set off now? Always outside the pursuit; in it, once their gap after the gun has passed.</summary>
        bool PursuitDue(MatchState ms, PlayerRef who)
        {
            if (!ms.Pursuit) return true;
            float delay = ms.StartDelayOf(who);
            if (delay <= 0f) return true;
            return ms.RunStartTime > 0f && net != null && net.SimulationTime >= ms.RunStartTime + delay;
        }

        /// <summary>Seconds until a player sets off in the pursuit (from the countdown's end when the gun hasn't gone yet).</summary>
        float PursuitDueIn(MatchState ms, PlayerRef who)
        {
            float delay = ms.StartDelayOf(who);
            if (ms.RunStartTime > 0f && net != null) return ms.RunStartTime + delay - (float)net.SimulationTime;
            return ms.SecondsLeft + delay;
        }

        /// <summary>The queue on this machine: our own runner and (host) our bots walk up behind the line; the pistol
        /// sounds for everyone who sets off.</summary>
        void UpdateOnlineQueue(MatchState ms)
        {
            var order = ms.PursuitOrder();
            int k = 0;
            foreach (var p in order)
            {
                var np = NetPlayer.Find(p);
                if (np == null) continue;
                bool isMe = np == NetPlayer.Local;
                bool started = isMe ? runner.IsRunning || runner.Finished : (bool)np.Running || np.Finished;
                if (started)
                {
                    if (ms.Phase == MatchPhase.Running && np.RunId == ms.RunNumber && pursuitStarted.Add(p))
                        AudioManager.Play(Sfx.StartGun, isMe ? 1f : 0.5f);   // the starting pistol
                    continue;
                }
                var r = isMe ? runner : np.OwnRunner;   // ours, or a bot this machine (the host) runs
                if (r != null && (isMe || np.IsBot) && !r.IsRunning)
                {
                    float target = SpawnPoint.x - k * BotMatch.QueueGap;
                    float dist = target - r.transform.position.x;
                    r.QueueTargetX = target;
                    r.QueueWalkSpeed = k == 0 ? Mathf.Max(BotMatch.QueueWalk, dist / Mathf.Max(0.15f, PursuitDueIn(ms, p))) : BotMatch.QueueWalk;
                }
                k++;
            }
        }

        /// <summary>MARATHON pursuit online: seconds until you set off (0 = running, or not a pursuit).</summary>
        public float OnlineMyStartIn
        {
            get
            {
                var ms = MatchState.Instance;
                if (ms == null || !ms.Pursuit || net == null || ms.Phase != MatchPhase.Running || runner == null || runner.IsRunning || runner.Finished) return 0f;
                if (!ms.IsParticipant(net.LocalPlayer)) return 0f;
                return Mathf.Max(0f, PursuitDueIn(ms, net.LocalPlayer));
            }
        }
    }
}
