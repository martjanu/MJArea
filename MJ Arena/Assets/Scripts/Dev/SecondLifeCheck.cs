#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MJArena.Dev
{
    /// <summary>
    /// SECOND LIFE on the DARK MAGE CASTLE: the runner holds SECOND LIFE and runs into each kind of castle hazard
    /// (a few of each, on every floor) without dodging. Expected: it is brought back, and it is still alive 1.5 s
    /// later (not put down right in front of a hazard: no new crash within 0.6 s) on the floor it ran on. In Play mode: SecondLifeCheck.Begin(); read Report when Done.
    /// </summary>
    public class SecondLifeCheck : MonoBehaviour
    {
        public static bool Done;
        public static string Report = "";
        /// <summary>How many of each hazard kind to try.</summary>
        public static int PerKind = 4;

        static Net.MultiplayerGame G { get { return Net.MultiplayerGame.Instance; } }
        static LevelGenerator L { get { return G.level; } }

        public static void Begin()
        {
            PlayerStats.Counting = false;
            Done = false; Report = "running...";
            var go = new GameObject("SecondLifeCheck");
            go.AddComponent<SecondLifeCheck>().StartCoroutine(go.GetComponent<SecondLifeCheck>().RunAll());
        }

        /// <summary>A spot to start from: x, the floor's top there, and presses (x, hold) on the way.</summary>
        class Try { public string what; public float from, floor; public float[] presses = new float[0]; }

        static float V(float x) { return TestPilot.Speed(x); }

        List<Try> Collect()
        {
            var list = new List<Try>();
            var count = new Dictionary<string, int>();
            var kinds = new[] { "Spikes", "PulseSpikes", "SwingAxe", "SwingMace", "Crusher", "FallingStone", "Barrel", "CastleWall", "CastleLift", "CrumbleStone", "Chandelier", "Fireball" };
            var all = new List<Transform>();
            foreach (Transform t in L.transform) all.Add(t);
            all.Sort((a, b) => a.position.x.CompareTo(b.position.x));
            foreach (var t in all)
            {
                string k = Array.IndexOf(kinds, t.name) >= 0 ? t.name : null;
                if (k == null) continue;
                float d = L.DistanceOf(t.position.x);
                if (d < 60f || d > 1950f) continue;
                int n; count.TryGetValue(k, out n);
                if (n >= PerKind) continue;
                float x = t.position.x, v = V(x);
                var tr = new Try { what = k };
                if (k == "Chandelier")
                {
                    var ch = t.GetComponent<Chandelier>();
                    if (ch.up) continue;   // the ACROSS ones are over a pit: grab it and never let go
                    tr.floor = ch.floorTop;
                    tr.from = x - v * 0.8f - 2f;
                    tr.presses = new[] { x - 0.5f - v * 0.22f, 0.42f };
                }
                else
                {
                    float y = t.position.y + 0.3f;
                    var bar = t.GetComponent<CastleBarrel>();
                    if (bar != null) { y = bar.floorY + 0.3f; x = bar.x0; }
                    tr.floor = L.GhostFloorAt(x - 4f, y);
                    if (float.IsNaN(tr.floor) || tr.floor < y - 3.5f) continue;   // not standing on a floor below it
                    tr.from = x - v * 1.2f;
                }
                if (float.IsNaN(L.GhostFloorAt(tr.from, tr.floor + 0.3f))) continue;
                count[k] = n + 1;
                list.Add(tr);
            }
            return list;
        }

        IEnumerator RunAll()
        {
            int keepMap = Maps.FullChoice;
            float keepBoxes = L.boxChance;
            Maps.FullChoice = Maps.CastleFull;
            var sb = new StringBuilder();
            int ok = 0, total = 0;
            G.Leave();
            L.boxChance = 0f;
            G.StartPractice(false);
            L.SetInterestRange(-50f, 3000f);
            yield return null; yield return null;
            while (G.Practice != Net.MultiplayerGame.PracticePhase.Running) yield return null;
            var tries = Collect();
            foreach (var tr in tries)
            {
                var r = G.runner;
                TestPilot.Run(tr.from, tr.floor, tr.from + 200f, tr.presses);
                L.SetInterestRange(tr.from - 60f, tr.from + 120f);
                yield return new WaitForFixedUpdate();
                r.ApplyEffect(BoxEffect.SecondLife);
                bool saved = false, died = false; string why = ""; float savedAt = 0f, xHit = 0f, xBack = 0f, yBack = 0f;
                Action<BoxEffect> onSaved = e => { if (!saved) { saved = true; savedAt = Time.time; xBack = r.transform.position.x; yBack = r.transform.position.y; } };
                float diedAt = 0f;
                Action<string> onDied = s => { died = true; diedAt = Time.time; why = s + " " + r.DeathBy; };
                float lastX = r.transform.position.x;
                r.Saved += onSaved; r.Died += onDied;
                float t0 = Time.time;
                while (!died && Time.time - t0 < 8f && !(saved && Time.time - savedAt > 1.5f))
                {
                    if (!saved) xHit = r.transform.position.x;
                    yield return null;
                }
                r.Saved -= onSaved; r.Died -= onDied;
                string bad = null;
                if (!saved && !died) bad = "never crashed (x=" + r.transform.position.x.ToString("0.0") + ")";
                else if (!saved) bad = "NOT brought back (" + why + ") at x=" + r.transform.position.x.ToString("0.0") + " y=" + r.transform.position.y.ToString("0.0");
                else if (died && diedAt - savedAt < 0.6f) bad = "brought back to x=" + xBack.ToString("0.0") + " y=" + yBack.ToString("0.0") + " but crashed again " + (diedAt - savedAt).ToString("0.00") + " s later (" + why + ")";
                else if (Mathf.Abs(yBack - 0.92f - tr.floor) > 0.3f) bad = "brought back on another floor (y=" + yBack.ToString("0.0") + ")";
                total++;
                if (bad == null) ok++;
                if (bad != null || saved)
                    sb.AppendLine((bad == null ? "OK   " : "FAIL ") + tr.what + " d=" + L.DistanceOf(tr.from).ToString("0") + " floor " + tr.floor.ToString("0.0")
                        + (bad != null ? " -> " + bad : " (hit x=" + xHit.ToString("0.0") + ", back " + (xHit - xBack).ToString("0") + " m to y=" + yBack.ToString("0.0") + (died ? ", hit again after " + (diedAt - savedAt).ToString("0.0") + " s" : "") + ")"));
                yield return new WaitForSeconds(0.1f);
            }
            G.Leave();
            L.boxChance = keepBoxes;
            Maps.FullChoice = keepMap;
            Report = ok + "/" + total + " as expected\n" + sb;
            Done = true;
            Destroy(gameObject);
        }
    }
}
#endif
