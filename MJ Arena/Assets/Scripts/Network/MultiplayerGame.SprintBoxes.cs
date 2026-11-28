using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace MJArena.Net
{
    // The sprint boxes that reach other runners - LIGHTNING, PINK SOAP - and the leader's distance for
    // LOSER BOOST. A runner opening one of these only says so (RunnerController's static events); this
    // decides who is hit, here and over the network.
    public partial class MultiplayerGame
    {
        readonly List<NetPlayer> zapCandidates = new List<NetPlayer>();

        void HookSprintBoxes()
        {
            RunnerController.LightningCast += OnLightningCast;
            RunnerController.FreezeCast += OnFreezeCast;
            RunnerController.SoapDropped += OnSoapDropped;
            RunnerController.RunnersAheadOf = RunnersAhead;
            Soap.Stepped = OnSoapStepped;
        }

        void UnhookSprintBoxes()
        {
            RunnerController.LightningCast -= OnLightningCast;
            RunnerController.FreezeCast -= OnFreezeCast;
            RunnerController.SoapDropped -= OnSoapDropped;
            if (RunnerController.RunnersAheadOf == (RunnerController.RaceCount)RunnersAhead) RunnerController.RunnersAheadOf = null;
            Soap.Stepped = null;
        }

        // ---------- LIGHTNING ----------

        void OnLightningCast(RunnerController caster)
        {
            if (Status == State.BotMatch && Bots != null) { Bots.CastLightning(caster); return; }
            if (Status != State.InRoom) return;   // practice: nobody else to strike
            var ms = MatchState.Instance;
            if (ms == null) return;
            var by = NetPlayer.FindByRunner(caster);
            // three random rivals among the leading 80% still running this run
            zapCandidates.Clear();
            foreach (var np in NetPlayer.All)
            {
                if (np == null || np == by || np.Object == null || !np.Object.IsValid) continue;
                if (np.RunId != ms.RunNumber || np.Dead || np.Finished || np.Hidden || !np.Running) continue;
                zapCandidates.Add(np);
            }
            zapCandidates.Sort((a, b) => DistanceOf(b).CompareTo(DistanceOf(a)));
            int pool = BoxEffects.LightningPool(zapCandidates.Count);
            zapCandidates.RemoveRange(pool, zapCandidates.Count - pool);
            for (int i = 0; i < BoxEffects.LightningTargets && zapCandidates.Count > 0; i++)
            {
                int k = Random.Range(0, zapCandidates.Count);
                zapCandidates[k].RPC_Zap(by != null ? by.Owner : PlayerRef.None);
                zapCandidates.RemoveAt(k);
            }
        }

        /// <summary>How far this player is on the track right now (our own runners exactly, others from the network).</summary>
        float DistanceOf(NetPlayer np)
        {
            return np.OwnRunner != null ? np.OwnRunner.Distance : level.DistanceOf(np.RealPosition.x);
        }

        /// <summary>
        /// Lightning struck this player (called on every machine, through NetPlayer.RPC_Zap): draw the bolt
        /// where they are on this screen; if their runner runs here, stun it; and slow any runner of ours that
        /// stands within a few metres of the strike (except the caster's: your own lightning never slows you).
        /// </summary>
        public void OnZapped(NetPlayer target, PlayerRef by)
        {
            if (target == null) return;
            var struck = target.OwnRunner;
            Vector3 at = struck != null ? struck.transform.position : target.DisplayPosition;
            var caster = NetPlayer.Find(by);   // the bolt - and the shock - in the caster's LIGHTNING style
            int style = caster != null ? caster.Look[CosmeticSlot.Lightning] : 0;
            LightningFx.Strike(at, style);
            if (struck != null) struck.Zap(style);

            float realX = struck != null ? struck.transform.position.x : target.RealPosition.x;
            if (NetPlayer.Local == null || NetPlayer.Local.Owner != by) JoltNear(runner, struck, realX, style);
            foreach (var np in NetPlayer.All)
                if (np != null && np.IsBot && np.OwnRunner != null && np.Owner != by) JoltNear(np.OwnRunner, struck, realX, style);
        }

        static void JoltNear(RunnerController r, RunnerController struck, float strikeX, int style)
        {
            if (r == null || r == struck) return;
            if (Mathf.Abs(r.transform.position.x - strikeX) <= BoxEffects.SplashMeters) r.Jolt(style);
        }

        // ---------- ICE STORM (the third FREEZE on the straight) ----------

        void OnFreezeCast(RunnerController caster)
        {
            if (Status == State.BotMatch && Bots != null) { Bots.CastFreeze(caster); return; }
            if (Status != State.InRoom) return;   // practice: nobody ahead to freeze
            var ms = MatchState.Instance;
            if (ms == null || caster == null) return;
            var by = NetPlayer.FindByRunner(caster);
            foreach (var np in NetPlayer.All)
            {
                if (np == null || np == by || np.Object == null || !np.Object.IsValid) continue;
                if (np.RunId != ms.RunNumber || np.Dead || np.Finished || np.Hidden || !np.Running) continue;
                if (DistanceOf(np) <= caster.Distance) continue;   // only the runners ahead
                np.RPC_IceStorm(by != null ? by.Owner : PlayerRef.None);
            }
        }

        /// <summary>A rival's ICE STORM caught this player (called on every machine through NetPlayer.RPC_IceStorm):
        /// the machine that runs its runner freezes it; everyone else sees the ice through the networked effect.</summary>
        public void OnIceStorm(NetPlayer target)
        {
            if (target != null && target.OwnRunner != null) target.OwnRunner.FreezeBy();
        }

        // ---------- PINK SOAP ----------

        void OnSoapDropped(RunnerController caster, float distance)
        {
            int id = Random.Range(1, int.MaxValue);
            if (Status == State.InRoom)
            {
                var by = NetPlayer.FindByRunner(caster);
                if (by != null) by.RPC_DropSoap(distance, id);   // every machine (this one too) places a copy
                return;
            }
            Soap.Spawn(level, distance, id, caster, caster.transform.position, caster.Outfit != null ? caster.Outfit.look[CosmeticSlot.Soap] : 0);
        }

        void OnSoapStepped(int id)
        {
            // online: the soap disappears for everyone (and nobody else can slip on it)
            if (Status == State.InRoom && NetPlayer.Local != null) NetPlayer.Local.RPC_SoapUsed(id);
        }

        // ---------- LOSER BOOST ----------

        /// <summary>Rivals of this runner still in the race (running or finished; crashed ones don't count),
        /// and how many of them are ahead of it.</summary>
        int RunnersAhead(RunnerController asking, out int rivals, out float leader)
        {
            rivals = 0;
            leader = asking != null ? asking.Distance : 0f;
            if (asking == null) return 0;
            if (Status == State.BotMatch && Bots != null) return Bots.RunnersAhead(asking, out rivals, out leader);
            if (Status != State.InRoom) return 0;
            var ms = MatchState.Instance;
            if (ms == null) return 0;
            int ahead = 0;
            foreach (var np in NetPlayer.All)
            {
                // OwnRunner: our own player or a host bot, measured exactly; everyone else from the network
                if (np == null || np.Object == null || !np.Object.IsValid || np.RunId != ms.RunNumber || np.Dead) continue;
                if (np.OwnRunner == asking) continue;
                if (np.OwnRunner != null && np.OwnRunner.IsDead) continue;
                float d = np.Finished || (np.OwnRunner != null && np.OwnRunner.Finished) ? level.FinishDistance
                        : np.OwnRunner != null ? np.OwnRunner.Distance
                        : level.DistanceOf(np.RealPosition.x);
                rivals++;
                if (d > asking.Distance) ahead++;
                leader = Mathf.Max(leader, d);
            }
            return ahead;
        }
    }
}
