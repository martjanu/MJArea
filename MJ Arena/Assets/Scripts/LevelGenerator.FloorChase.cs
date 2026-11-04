using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // The castle (castleNew - practice, bot match and online): stay on one floor too long and something comes after
    // you - the boulder on the ground floor, the Dark Mage spirit on the floors above. The ways off each floor are
    // recorded while building, so a chase only starts when there is a way out ahead in time.
    public partial class LevelGenerator
    {
        readonly List<float>[] castleExits = { new List<float>(), new List<float>(), new List<float>() };

        void ClearExits() { foreach (var l in castleExits) l.Clear(); }

        void AddExit(int floor, float x) { if (floor >= 0 && floor < castleExits.Length) castleExits[floor].Add(x); }

        /// <summary>Holes and blue mirrors off a floor; an upper floor also ends in a drop to the one below.</summary>
        void AddLaneExits(Lane L)
        {
            foreach (var h in L.holes) AddExit(L.ln, (h.x + h.y) * 0.5f);
            foreach (var m in L.mirrors) AddExit(L.ln, m);
            if (L.ln > 0) AddExit(L.ln, L.to);
        }

        /// <summary>Which castle floor a runner at this height is on (0 = ground; a jump doesn't change it).</summary>
        public int CastleFloorAt(float runnerY)
        {
            return Mathf.Clamp(Mathf.RoundToInt((runnerY - 0.92f - LaneTop(0)) / CastleLaneGap), 0, castleExits.Length - 1);
        }

        /// <summary>A way off this floor between a little ahead of x and `within` metres ahead.</summary>
        public bool CastleExitAhead(int floor, float x, float within)
        {
            foreach (var e in castleExits[floor]) if (e > x + 2f && e < x + within) return true;
            return false;
        }

        void MakeFloorChase()
        {
            var go = new GameObject("FloorChase");
            go.transform.SetParent(transform, false);
            go.AddComponent<FloorChase>().level = this;
            Track(go, float.MaxValue);
        }

        /// <summary>Sets a chase off after this runner on its floor right now (it ends when the runner leaves it).</summary>
        public CastleChase StartFloorChase(int floor, float x, RunnerController who)
        {
            var go = new GameObject(floor == 0 ? "BoulderChase" : "SpiritChase");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, LaneTop(floor), 0f);
            var c = go.AddComponent<CastleChase>();
            c.kind = floor == 0 ? CastleChase.Kind.Boulder : CastleChase.Kind.Spirit;
            c.triggerX = x - 4f; c.floorTop = LaneTop(floor); c.endX = x + 1000f;
            c.endOnLeave = true; c.oneShot = true;
            c.only = who;   // its own chase: others passing the same spot keep their own count
            return c;
        }
    }

    /// <summary>
    /// Counts how long each runner run on this machine (you, bot-match bots, the host's room bots; other players count
    /// on their own machines) has been on the same floor; after `Limit` seconds a chase starts after it (as soon as a
    /// way off the floor lies ahead, close enough to reach before it catches you). Changing floor starts the count again.
    /// </summary>
    public class FloorChase : MonoBehaviour
    {
        public const float Limit = 10f;
        /// <summary>The way out must come within this many seconds of running (a chase catches you after ~10 s;
        /// obstacles on the way cost time too).</summary>
        const float ExitWithin = 6.5f;

        public LevelGenerator level;
        class Count { public int floor = -1; public float since; public CastleChase active; }
        readonly Dictionary<RunnerController, Count> counts = new Dictionary<RunnerController, Count>();
        RunnerController[] runners = new RunnerController[0];
        float nextLook;

        void Update()
        {
            if (level == null || !CastleChase.Enabled) return;
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + 0.5f;
                runners = FindObjectsByType<RunnerController>(FindObjectsSortMode.None);
            }
            foreach (var r in runners)
            {
                if (r == null || r.level != level) continue;
                Count c;
                if (!counts.TryGetValue(r, out c)) { c = new Count(); counts[r] = c; }
                Vector3 p = r.transform.position;
                float d = level.DistanceOf(p.x);
                // only while running in the castle part (not the finish straight)
                if (!r.IsRunning || r.IsDead || r.IsHidden || d >= level.FlatFromDistance - 5f) { c.floor = -1; continue; }

                int f = level.CastleFloorAt(p.y);
                if (f != c.floor) { c.floor = f; c.since = Time.time; continue; }
                if (c.active != null || Time.time - c.since < Limit) continue;
                if (!level.CastleExitAhead(f, p.x, level.SpeedAt(d) * ExitWithin)) continue;   // no way out in time: wait for one
                c.active = level.StartFloorChase(f, p.x, r);
                c.since = Time.time;   // still here 10 s after this one: another
            }
        }
    }
}
