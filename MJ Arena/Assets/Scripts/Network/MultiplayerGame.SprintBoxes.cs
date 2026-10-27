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
            RunnerController.SoapDropped += OnSoapDropped;
            RunnerController.LeaderDistanceOf = LeaderDistance;
            Soap.Stepped = OnSoapStepped;
        }

        void UnhookSprintBoxes()
        {
            RunnerController.LightningCast -= OnLightningCast;
            RunnerController.SoapDropped -= OnSoapDropped;
            if (RunnerController.LeaderDistanceOf == (System.Func<RunnerController, float>)LeaderDistance) RunnerController.LeaderDistanceOf = null;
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
            // three random rivals still running this run
            zapCandidates.Clear();
            foreach (var np in NetPlayer.All)
            {
                if (np == null || np == by || np.Object == null || !np.Object.IsValid) continue;
                if (np.RunId != ms.RunNumber || np.Dead || np.Finished || np.Hidden || !np.Running) continue;
                zapCandidates.Add(np);
            }
            for (int i = 0; i < BoxEffects.LightningTargets && zapCandidates.Count > 0; i++)
            {
                int k = Random.Range(0, zapCandidates.Count);
                zapCandidates[k].RPC_Zap(by != null ? by.Owner : PlayerRef.None);
                zapCandidates.RemoveAt(k);
            }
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
            LightningFx.Strike(at);
            if (struck != null) struck.Zap();

            float realX = struck != null ? struck.transform.position.x : target.RealPosition.x;
            if (NetPlayer.Local == null || NetPlayer.Local.Owner != by) JoltNear(runner, struck, realX);
            foreach (var np in NetPlayer.All)
                if (np != null && np.IsBot && np.OwnRunner != null && np.Owner != by) JoltNear(np.OwnRunner, struck, realX);
        }

        static void JoltNear(RunnerController r, RunnerController struck, float strikeX)
        {
            if (r == null || r == struck) return;
            if (Mathf.Abs(r.transform.position.x - strikeX) <= BoxEffects.SplashMeters) r.Jolt();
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
            Soap.Spawn(level, distance, id, caster, caster.transform.position);
        }

        void OnSoapStepped(int id)
        {
            // online: the soap disappears for everyone (and nobody else can slip on it)
            if (Status == State.InRoom && NetPlayer.Local != null) NetPlayer.Local.RPC_SoapUsed(id);
        }

        // ---------- LOSER BOOST ----------

        /// <summary>How far the leader of this race is (finished runners count as at the line).</summary>
        float LeaderDistance(RunnerController asking)
        {
            float best = asking != null ? asking.Distance : 0f;
            if (Status == State.BotMatch && Bots != null) return Mathf.Max(best, Bots.LeaderDistance());
            if (Status != State.InRoom) return best;
            var ms = MatchState.Instance;
            if (ms == null) return best;
            if (!runner.IsDead) best = Mathf.Max(best, runner.Finished ? level.FinishDistance : runner.Distance);
            foreach (var np in NetPlayer.All)
            {
                if (np == null || np.Object == null || !np.Object.IsValid || np.RunId != ms.RunNumber || np.Dead) continue;
                float d = np.Finished ? level.FinishDistance
                        : np.OwnRunner != null ? np.OwnRunner.Distance
                        : level.DistanceOf(np.RealPosition.x);
                best = Mathf.Max(best, d);
            }
            return best;
        }
    }
}
