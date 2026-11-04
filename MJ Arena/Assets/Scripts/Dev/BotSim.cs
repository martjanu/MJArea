#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using MJArena.Net;

namespace MJArena.Dev
{
    /// <summary>
    /// Editor-only: runs bot matches fast and reports where bots die (to check hints and tune difficulty).
    /// </summary>
    public class BotSim : MonoBehaviour
    {
        public static bool Done;
        public static string Report = "";
        public static readonly List<float> Distances = new List<float>();
        public static readonly List<float> RunBest = new List<float>();   // winning bot distance per run

        int runsWanted;
        bool perfect;
        float cap;
        BotDifficulty diff;
        int bots;
        public static bool detail = true;

        static string Detail(float x)
        {
            var g = MultiplayerGame.Instance;
            var sb = new StringBuilder("   track around x=" + x.ToString("0.0") + ":\n");
            foreach (Transform t in g.level.transform)
            {
                var c = t.GetComponent<Collider2D>();
                if (c == null) continue;
                var b = c.bounds;
                if (b.max.x < x - 16f || b.min.x > x + 4f) continue;
                sb.Append("     " + t.name + " x[" + b.min.x.ToString("0.0") + "," + b.max.x.ToString("0.0") + "] y[" + b.min.y.ToString("0.0") + "," + b.max.y.ToString("0.0") + "]\n");
            }
            sb.Append("   hints:");
            foreach (var h in g.level.Hints) if (h.x > x - 16f && h.x < x + 4f) sb.Append(" " + h.kind + "@" + h.x.ToString("0.0") + "/" + h.hold.ToString("0.00"));
            return sb.ToString();
        }
        readonly StringBuilder log = new StringBuilder();
        readonly Dictionary<string, int> causes = new Dictionary<string, int>();

        public static void Begin(int bots, BotDifficulty diff, bool perfect, int runs, float timeScale, float capMeters)
        {
            PlayerStats.Counting = false;   // test runs never go into the player's statistics
            Done = false; Report = "running..."; Distances.Clear(); RunBest.Clear();
            var go = new GameObject("BotSim");
            var s = go.AddComponent<BotSim>();
            s.bots = bots; s.diff = diff; s.perfect = perfect; s.runsWanted = runs; s.cap = capMeters;
            Time.timeScale = timeScale;
            BotMatch.SimRunUntilAllDead = true;
            BotBrain.TraceOn = true;
            s.StartCoroutine(s.Run());
        }

        static string Around(float x, float y)
        {
            var names = new SortedDictionary<string, int>();
            foreach (Transform t in MultiplayerGame.Instance.level.transform)
            {
                var c = t.GetComponent<Collider2D>();
                float cx = c != null ? c.bounds.center.x : t.position.x;
                float half = c != null ? c.bounds.extents.x : 0.5f;
                if (cx + half < x - 3f || cx - half > x + 2f) continue;
                if (t.name == "Ground" || t.name == "SawRail") continue;
                int n; names.TryGetValue(t.name, out n); names[t.name] = n + 1;
            }
            var sb = new StringBuilder();
            foreach (var kv in names) sb.Append(kv.Key + (kv.Value > 1 ? "x" + kv.Value : "") + " ");
            return sb.ToString().Trim();
        }

        IEnumerator Run()
        {
            var g = MultiplayerGame.Instance;
            g.Leave();
            yield return null;
            g.StartBotMatch(bots, 10, diff);
            var bm = g.Bots;
            log.AppendLine("start: status=" + g.Status + " bm=" + (bm != null));
            foreach (var p in bm.Players) if (p.Brain != null) p.Brain.perfect = perfect;
            int done = 0;
            while (done < runsWanted && g.Bots == bm)
            {
                // wait for this run to start
                while (bm.CurrentPhase != BotMatch.Phase.Running && g.Bots == bm) yield return null;
                var dead = new HashSet<BotMatch.Participant>();
                int runStartIndex = Distances.Count;
                while (g.Bots == bm)
                {
                    bool running = bm.CurrentPhase == BotMatch.Phase.Running;
                    float lead = 0f;
                    foreach (var p in bm.Players)
                    {
                        if (!p.IsBot) continue;
                        if (p.Runner.IsDead && !dead.Contains(p))
                        {
                            dead.Add(p);
                            float d = Mathf.Max(0f, p.Runner.Distance);
                            Distances.Add(d);
                            var pos = p.Runner.transform.position;
                            string where = p.Runner.DeathReason + "/" + p.Runner.DeathBy + " | " + Around(pos.x, pos.y);
                            int c; causes.TryGetValue(where, out c); causes[where] = c + 1;
                            if (perfect && detail) log.AppendLine(Detail(pos.x) + "\n   trace: " + string.Join(" | ", p.Brain.Trace.ToArray()));
                            if (perfect) log.AppendLine("died " + d.ToString("0") + "m (" + p.Runner.DeathReason + " " + p.Runner.DeathBy + ") y=" + pos.y.ToString("0.0") + " grav=" + p.Runner.GravityDir
                                + " lastPress@" + p.Brain.LastPressX.ToString("0.0") + "(plan " + p.Brain.LastPlannedX.ToString("0.0") + ") hold " + p.Brain.LastPressHold.ToString("0.00")
                                + " x=" + pos.x.ToString("0.0") + " near: " + where);
                        }
                        if (!p.Runner.IsDead) lead = Mathf.Max(lead, p.Runner.Distance);
                    }
                    if (lead > cap)
                    {
                        foreach (var p in bm.Players)
                            if (p.IsBot && !p.Runner.IsDead) { Distances.Add(cap); p.Runner.Die("cap"); dead.Add(p); }
                    }
                    if (!running) break;   // deaths of the last frame were recorded above
                    yield return null;
                }
                // the survivor (last one standing) is stopped, not dead: count its distance too
                foreach (var p in bm.Players)
                    if (p.IsBot && !dead.Contains(p)) { Distances.Add(Mathf.Max(0f, p.Runner.Distance)); dead.Add(p); }
                float best = 0f;
                for (int k = runStartIndex; k < Distances.Count; k++) best = Mathf.Max(best, Distances[k]);
                RunBest.Add(best);
                while (bm.CurrentPhase != BotMatch.Phase.Countdown && g.Bots == bm)
                {
                    if (bm.CurrentPhase == BotMatch.Phase.RunResults || bm.CurrentPhase == BotMatch.Phase.MatchOver) bm.Continue();   // results wait for NEXT now
                    yield return null;
                }
                done++;
                log.AppendLine("run " + done + " ended: phase=" + (bm != null ? bm.CurrentPhase.ToString() : "-") + " same=" + (g.Bots == bm));
            }
            log.AppendLine("loop exit: same=" + (g.Bots == bm) + " status=" + g.Status);
            Time.timeScale = 1f;
            BotMatch.SimRunUntilAllDead = false;
            g.Leave();

            var sb = new StringBuilder();
            Distances.Sort();
            float sum = 0f; foreach (var d in Distances) sum += d;
            int n = Distances.Count;
            if (n > 0)
            {
                sb.AppendLine(diff + (perfect ? " PERFECT" : "") + "  samples=" + n + "  mean=" + (sum / n).ToString("0") + "m  median=" + Distances[n / 2].ToString("0")
                    + "  p10=" + Distances[n / 10].ToString("0") + "  p90=" + Distances[Mathf.Min(n - 1, n * 9 / 10)].ToString("0") + "  min=" + Distances[0].ToString("0") + "  max=" + Distances[n - 1].ToString("0"));
            }
            sb.AppendLine("death places (objects near):");
            var list = new List<KeyValuePair<string, int>>(causes);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            foreach (var kv in list) sb.AppendLine("  " + kv.Value + "x  " + kv.Key);
            sb.Append(log);
            Report = sb.ToString();
            Done = true;
            Destroy(gameObject);
        }
    }
}
#endif
