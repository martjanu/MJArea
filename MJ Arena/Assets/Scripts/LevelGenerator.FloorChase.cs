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
        /// <summary>Where an upper floor simply ends (you drop to the one below without doing anything): not a way out
        /// of a chase - running on would be enough to get away.</summary>
        readonly List<float>[] castleEnds = { new List<float>(), new List<float>(), new List<float>() };

        void ClearExits() { foreach (var l in castleExits) l.Clear(); foreach (var l in castleEnds) l.Clear(); }

        void AddExit(int floor, float x) { if (floor >= 0 && floor < castleExits.Length) castleExits[floor].Add(x); }

        /// <summary>Holes and blue mirrors off a floor; an upper floor also ends in a drop to the one below.</summary>
        void AddLaneExits(Lane L)
        {
            foreach (var h in L.holes) AddExit(L.ln, (h.x + h.y) * 0.5f);
            foreach (var m in L.mirrors) AddExit(L.ln, m);
            if (L.ln > 0 && L.ln < castleEnds.Length) castleEnds[L.ln].Add(L.to);
        }

        /// <summary>Which castle floor a runner at this height is on (0 = ground; a jump doesn't change it).</summary>
        public int CastleFloorAt(float runnerY)
        {
            return Mathf.Clamp(Mathf.RoundToInt((runnerY - 0.92f - LaneTop(0)) / CastleLaneGap), 0, castleExits.Length - 1);
        }

        /// <summary>A way off this floor (one you have to take: a hole, a mirror, a chandelier, a climb) between a little
        /// ahead of x and `within` metres ahead.</summary>
        public bool CastleExitAhead(int floor, float x, float within)
        {
            foreach (var e in castleExits[floor]) if (e > x + 2f && e < x + within) return true;
            return false;
        }

        /// <summary>How far ahead the next way off this floor you have to take is (NaN = none within `within`).</summary>
        public float CastleExitDistance(int floor, float x, float within)
        {
            float best = float.NaN;
            foreach (var e in castleExits[floor])
                if (e > x + 2f && e < x + within && (float.IsNaN(best) || e - x < best)) best = e - x;
            return best;
        }

        /// <summary>Does this floor end (a plain drop to the floor below) within `within` metres ahead?</summary>
        public bool CastleEndAhead(int floor, float x, float within)
        {
            foreach (var e in castleEnds[floor]) if (e > x - 1f && e < x + within) return true;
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
            c.faster = CastleChase.StartGap / FloorChase.CatchSeconds;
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
        /// <summary>A floor chase's usual catch time (the real one follows the next way out: CatchMin..).</summary>
        public const float CatchSeconds = 6.5f;

        public LevelGenerator level;
        /// <summary>It catches you a little after the next way out you could have taken: never before you had a chance
        /// to get off the floor, never so late that just dodging the obstacles is enough.</summary>
        // AfterExit 3 s: taking the way off takes time (a cube climb, a swing) - at 1.5 s the boulder crushed runners
        // still on the first cubes, now that a high jump no longer counts as getting away
        public const float CatchMin = 5f, AfterExit = 3f;
        /// <summary>Tests: floor chases started.</summary>
        public static int Started;
        /// <summary>Tests: floor changes counted (a new floor = the 10 s start again).</summary>
        public static int FloorChanges;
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

                // the floor changes only when you stand on another one: a high jump, a jump pad or a swing in the air
                // is still the floor you took off from (before, a jump over 3.5 m restarted the 10 s)
                int f = level.CastleFloorAt(p.y);
                if (c.floor < 0) { c.floor = f; c.since = Time.time; continue; }
                if (f != c.floor && r.IsGrounded) { c.floor = f; c.since = Time.time; FloorChanges++; continue; }
                f = c.floor;
                if (c.active != null || Time.time - c.since < Limit) continue;
                if (!r.IsGrounded) continue;   // it sets off once you are back on this floor
                // 10 s on one floor: it comes, whatever is ahead - get off the floor (a mirror, a chandelier, a climb,
                // a hole) to survive. It reaches you a moment after the next way off.
                float v = level.SpeedAt(d);
                float exit = level.CastleExitDistance(f, p.x, v * 30f);
                if (float.IsNaN(exit)) continue;   // (no way off this floor at all ahead: the track always has one - wait for it)
                float catchIn = Mathf.Max(exit / v + AfterExit, CatchMin);
                c.active = level.StartFloorChase(f, p.x, r);
                Started++;
                // it reaches you when its front is at you: the gap to close is StartGap less its reach (~1.7 m) - closing the
                // whole StartGap in catchIn caught runners ~20 % early, before a far way out
                c.active.faster = (CastleChase.StartGap - 1.7f) / catchIn;
                c.active.maxSeconds = catchIn + 2f;
                c.since = Time.time;   // still here 10 s after this one: another
            }
        }
    }
}
