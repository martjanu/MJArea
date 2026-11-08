#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MJArena.Dev
{
    /// <summary>
    /// SPARTA fairness check (developer: "no perfect-jump obstacles, people aren't perfect every time"): for each
    /// obstacle kind, sweeps the take-off point (and for the overhang the hold) and reports the window that works, in
    /// seconds of running. Timed hazards are swept over their phase too; the worst phase is what counts.
    /// In Play mode, SPARTA 2.5 km practice: <c>MJArena.Dev.SpartaWindows.Begin()</c>, read <c>Report</c> when <c>Done</c>.
    /// </summary>
    public class SpartaWindows : MonoBehaviour
    {
        public static bool Done;
        public static string Report = "";
        /// <summary>A window narrower than this (seconds) is flagged.</summary>
        public const float MinWindow = 0.15f;
        /// <summary>Only the timed hazard with this name (empty = everything).</summary>
        public static string Only = "";

        static Net.MultiplayerGame G { get { return Net.MultiplayerGame.Instance; } }
        static float Road { get { return G.level.baseGroundY; } }

        public static void Begin()
        {
            PlayerStats.Counting = false;
            Done = false; Report = "running...";
            // one at a time (a retried MCP call once started five, all moving the same runner)
            foreach (var old in Object.FindObjectsByType<SpartaWindows>(FindObjectsSortMode.None)) Destroy(old.gameObject);
            var go = new GameObject("SpartaWindows");
            go.AddComponent<SpartaWindows>().StartCoroutine(go.GetComponent<SpartaWindows>().Run());
        }

        // one trial: start at `from` on the floor at `floorY`, press at `take` for `hold` s (NaN = no press);
        // the result is read when the runner passes `endX`, dies, or 4 s pass
        float pressAt = float.NaN, pressHold;
        RunnerController R { get { return G.runner; } }

        void FixedUpdate()
        {
            if (float.IsNaN(pressAt) || R == null) return;
            if (R.transform.position.x >= pressAt) { GameInput.SimulatePress(pressHold); pressAt = float.NaN; }
        }

        IEnumerator Trial(float from, float floorY, float take, float hold, float endX, System.Func<bool> okAtEnd, bool[] result, System.Action started = null)
        {
            int bumps = RunnerController.Bumps;
            R.ResetAt(new Vector3(from, floorY + 0.95f, 0f));
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            float ls = (float)typeof(LevelGenerator).GetField("startX", bf).GetValue(G.level);
            typeof(RunnerController).GetField("startX", bf).SetValue(R, ls);
            pressAt = take; pressHold = hold;
            R.StartRunning();
            if (started != null) started();   // (after StartRunning: it may restart the run clock)
            float t0 = Time.time;
            while (!R.IsDead && R.transform.position.x < endX && Time.time - t0 < 4f) yield return new WaitForFixedUpdate();
            result[0] = !R.IsDead && R.transform.position.x >= endX && RunnerController.Bumps == bumps && (okAtEnd == null || okAtEnd());
        }

        /// <summary>Sweeps take-off x over [a, b]; the longest run of successes, in seconds at speed v.</summary>
        IEnumerator Sweep(float a, float b, float step, float from, float floorY, float hold, float endX, System.Func<bool> ok, float v, float[] outWin, System.Action before = null)
        {
            int best = 0, cur = 0;
            var r = new bool[1];
            for (float x = a; x <= b + 0.001f; x += step)
            {
                yield return Trial(from, floorY, x, hold, endX, ok, r, before);
                if (r[0]) { cur++; best = Mathf.Max(best, cur); } else cur = 0;
            }
            outWin[0] = best * step / v;
        }

        static Transform First(string name, System.Func<Transform, bool> f = null)
        {
            Transform best = null;
            foreach (Transform t in G.level.transform)
                if (t.name == name && t.position.x > G.level.XOf(60f) && (f == null || f(t)) && (best == null || t.position.x < best.position.x)) best = t;
            return best;
        }

        static float FloorAt(float x)
        {
            float top = float.NegativeInfinity;
            foreach (var h in Physics2D.RaycastAll(new Vector2(x, 30f), Vector2.down, 60f))
                if (!h.collider.isTrigger && h.point.y > top) top = h.point.y;
            return top;
        }

        /// <summary>Clears every other obstacle around [x0, x1] (the road stays): only the one under test is met.</summary>
        static void Isolate(float x0, float x1, params Transform[] keep)
        {
            var keepSet = new HashSet<Transform>(keep);
            foreach (Transform t in G.level.transform)
            {
                if (keepSet.Contains(t) || t.name == "Ground" || t.name.StartsWith("Sparta") || t.name == "XerxesThroneChase") continue;
                var c = t.GetComponent<Collider2D>();
                float lo = c != null ? c.bounds.min.x : t.position.x, hi = c != null ? c.bounds.max.x : t.position.x;
                var pb = t.GetComponent<PhalanxBlock>(); if (pb != null) { lo = t.position.x; hi = t.position.x + pb.length; }
                var rs = t.GetComponent<RollingShield>(); if (rs != null) { lo = rs.fromX - 1f; hi = rs.toX + 1f; }
                if (hi >= x0 && lo <= x1) Object.Destroy(t.gameObject);
            }
        }

        static string Line(string what, float win)
        {
            return (win >= MinWindow ? "OK   " : "TIGHT") + " " + what + ": " + (win * 1000f).ToString("0") + " ms";
        }

        IEnumerator Run()
        {
            var sb = new StringBuilder();
            SpartaCavalry.Enabled = false;
            G.level.boxChance = 0f;
            Time.timeScale = 2f;
            G.StartPractice(false);
            G.level.SetInterestRange(-50f, 3000f);
            yield return null; yield return null; yield return null;
            var w = new float[1];
            if (!string.IsNullOrEmpty(Only)) goto timed;

            // caltrops: the longest patch, full and medium jumps
            Transform cal = null;
            foreach (Transform t in G.level.transform)
                if (t.name == "Caltrops" && Mathf.Abs(t.position.y - Road) < 0.1f && FloorAt(t.position.x - 6f) <= Road + 0.05f
                    && (cal == null || t.GetComponent<BoxCollider2D>().size.x > cal.GetComponent<BoxCollider2D>().size.x)) cal = t;
            if (cal != null)
            {
                float cx = cal.position.x, cw = cal.GetComponent<BoxCollider2D>().size.x + 0.2f, v = TestPilot.Speed(cx);
                Isolate(cx - 16f, cx + cw + 3f, cal);
                foreach (float hold in new[] { 0.42f, 0.2f })
                {
                    yield return Sweep(cx - 10f, cx, 0.2f, cx - 14f, Road, hold, cx + cw + 1.2f, null, v, w);
                    sb.AppendLine(Line("caltrops " + cw.ToString("0.0") + " m, hold " + hold, w[0]));
                }
            }
            else sb.AppendLine("n/a  caltrops");

            // wicker wall (a bump, not a crash, but it costs the run)
            var wk = First("Wicker");
            if (wk != null)
            {
                float x0 = wk.position.x - 0.4f, v = TestPilot.Speed(x0);
                Isolate(x0 - 14f, x0 + 3f, wk);
                yield return Sweep(x0 - 8f, x0, 0.2f, x0 - 12f, Road, 0.42f, x0 + 2f, null, v, w);
                sb.AppendLine(Line("wicker wall 1.6 m", w[0]));
            }

            // onto a phalanx block from the road (no launch in front of it)
            var ph = First("Phalanx", t => FloorAt(t.position.x - 4f) <= Road + 0.05f && First("ShieldLaunch", s => Mathf.Abs(s.position.x - t.position.x) < 10f) == null);
            if (ph != null)
            {
                float left = ph.position.x, v = TestPilot.Speed(left);
                Isolate(left - 14f, left + 4f, ph);
                System.Func<bool> up = () => R.transform.position.y - 0.95f > Road + 1.2f;
                yield return Sweep(left - 8f, left, 0.2f, left - 12f, Road, 0.42f, left + 3f, up, v, w);
                sb.AppendLine(Line("phalanx from the road", w[0]));
            }

            // the widest plain gap between two blocks (rim to rim)
            PhalanxBlock a = null, b = null; float widest = 0f;
            var blocks = new List<PhalanxBlock>();
            foreach (Transform t in G.level.transform) { var pb = t.GetComponent<PhalanxBlock>(); if (pb != null) blocks.Add(pb); }
            blocks.Sort((p, q) => p.transform.position.x.CompareTo(q.transform.position.x));
            for (int i = 0; i + 1 < blocks.Count; i++)
            {
                float end = blocks[i].transform.position.x + blocks[i].length, gap = blocks[i + 1].transform.position.x - end;
                float reach = TestPilot.Speed(end) * 0.7f;
                if (gap > 0.5f && gap < reach * 0.8f && gap > widest && blocks[i].length > 8f) { widest = gap; a = blocks[i]; b = blocks[i + 1]; }
            }
            if (a != null)
            {
                float end = a.transform.position.x + a.length, left2 = b.transform.position.x, v = TestPilot.Speed(end);
                Isolate(end - 9f, left2 + 3f, a.transform, b.transform);
                float rim = a.transform.position.y + PhalanxBlock.RimLow;
                System.Func<bool> up = () => R.transform.position.y - 0.95f > Road + 1.2f;
                yield return Sweep(end - 8f, end, 0.2f, end - 7.5f, rim, 0.42f, left2 + 2f, up, v, w);
                sb.AppendLine(Line("plain gap " + widest.ToString("0.0") + " m (rim to rim)", w[0]));
            }

            // the overhang: which holds work from the hinted take-off, and the take-off window for a 0.12 s tap
            var oh = First("Overhang");
            if (oh != null)
            {
                Transform calo = null;
                foreach (Transform t in G.level.transform) if (t.name == "Caltrops" && Mathf.Abs(t.position.x - (oh.position.x - oh.GetComponent<BoxCollider2D>().size.x * 0.5f + 1.2f)) < 0.3f) calo = t;
                float cx = calo != null ? calo.position.x : oh.position.x, v = TestPilot.Speed(cx), endX = cx + 4.5f;
                Isolate(cx - 14f, endX + 1f, oh, calo);
                var r = new bool[1]; float maxHold = -1f;
                for (float hold = 0f; hold <= 0.42f; hold += 0.03f)
                {
                    yield return Trial(cx - 12f, Road, cx - v * 0.13f, hold, endX, null, r);
                    if (r[0]) maxHold = hold;
                }
                sb.AppendLine((maxHold >= 0.18f ? "OK   " : "TIGHT") + " overhang: holds up to " + (maxHold * 1000f).ToString("0") + " ms pass");
                yield return Sweep(cx - 6f, cx, 0.2f, cx - 12f, Road, 0.12f, endX, null, v, w);
                sb.AppendLine(Line("overhang, 120 ms tap", w[0]));
            }
            else sb.AppendLine("n/a  overhang");

            // timed hazards: the worst phase
            timed:
            if (string.IsNullOrEmpty(Only) || Only == "HotVent") yield return Timed(sb, "HotVent", 8, t => { var h = t.GetComponent<HotVent>(); return (System.Action<float>)(p => h.phase = Mathf.Repeat(p - RunClock.Now / HotVent.Cycle, 1f)); }, false);
            if (string.IsNullOrEmpty(Only) || Only == "Immortal") yield return Timed(sb, "Immortal", 8, t => { var h = t.GetComponent<ImmortalAmbush>(); return (System.Action<float>)(p => h.phase = Mathf.Repeat(p - RunClock.Now / ImmortalAmbush.Cycle, 1f)); }, false);
            if (string.IsNullOrEmpty(Only) || Only == "RollingShield") yield return Timed(sb, "RollingShield", 8, t => { var h = t.GetComponent<RollingShield>(); float per = (h.toX - h.fromX) / RollingShield.Speed + RollingShield.Rest; return (System.Action<float>)(p => h.phase = Mathf.Repeat(p - RunClock.Now / per, 1f)); }, false);
            if (string.IsNullOrEmpty(Only) || Only == "SpearHedge") yield return Timed(sb, "SpearHedge", 8, t => { var h = t.GetComponent<SpearHedge>(); return (System.Action<float>)(p => h.phase = Mathf.Repeat(p - RunClock.Now / (SpartaLook.Beat * 4f), 1f)); }, true);

            Time.timeScale = 1f;
            Report = sb.ToString();
            Done = true;
        }

        IEnumerator Timed(StringBuilder sb, string name, int phases, System.Func<Transform, System.Action<float>> setter, bool onBlock)
        {
            Transform t = null;
            if (onBlock)
            {
                foreach (var h in Object.FindObjectsByType<SpearHedge>(FindObjectsSortMode.None))
                    if (h.transform.position.x > G.level.XOf(60f) && (t == null || h.transform.position.x < t.position.x)) t = h.transform;
            }
            else t = First(name);
            if (t == null) { sb.AppendLine("n/a  " + name); yield break; }
            float x0 = name == "RollingShield" ? t.GetComponent<RollingShield>().fromX : (name == "SpearHedge" ? t.position.x - 0.35f : t.position.x - 0.6f);
            float x1 = name == "RollingShield" ? t.GetComponent<RollingShield>().toX : (name == "SpearHedge" ? t.position.x + 2f : t.position.x + 1.5f);
            float floor = onBlock ? t.position.y : Road, v = TestPilot.Speed(x0);
            if (onBlock) Isolate(x0 - 10f, x1 + 2f, t.parent); else Isolate(x0 - 10f, x1 + 2f, t);
            var set = setter(t);
            float worst = float.MaxValue; int noJump = 0;
            var w = new float[1]; var r = new bool[1];
            for (int k = 0; k < phases; k++)
            {
                float p = k / (float)phases;
                // the phase is set as each trial starts, so every trial meets the hazard in the same state
                yield return Trial(x0 - 9f, floor, float.NaN, 0f, x1 + 1.5f, null, r, () => set(p));
                if (r[0]) { noJump++; continue; }
                yield return Sweep(x0 - 8f, name == "RollingShield" ? x1 : x0 + 0.5f, 0.25f, x0 - 9f, floor, 0.42f, x1 + 1.5f, null, v, w, () => set(p));
                worst = Mathf.Min(worst, w[0]);
            }
            if (worst == float.MaxValue) sb.AppendLine("OK    " + name + ": never needed a jump (" + phases + " phases)");
            else sb.AppendLine(Line(name + " worst phase (" + noJump + "/" + phases + " need no jump)", worst));
        }
    }
}
#endif
