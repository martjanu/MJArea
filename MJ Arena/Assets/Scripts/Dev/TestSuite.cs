#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MJArena.Dev
{
    /// <summary>
    /// Editor-only automated play test of every gadget, both "use it" and "avoid it" ways.
    /// Start in Play mode: TestSuite.Start(); read TestSuite.Report when TestSuite.Done.
    /// </summary>
    public class TestSuite : MonoBehaviour
    {
        public static bool Done;
        public static string Report = "";
        /// <summary>Run only cases whose name contains this (null = all), each this many times.</summary>
        public static string Only;
        public static int Repeat = 1;

        struct Case
        {
            public string name;
            public bool expectPass;
            public Func<Setup> make;   // null result = object not found
        }

        public struct Setup { public float from, ground, end; public float[] presses; }

        public static void Begin()
        {
            PlayerStats.Counting = false;   // test runs never go into the player's statistics
            Done = false; Report = "running...";
            var go = new GameObject("TestSuite");
            go.AddComponent<TestSuite>().StartCoroutine(go.GetComponent<TestSuite>().RunAll());
        }

        static Net.MultiplayerGame G { get { return Net.MultiplayerGame.Instance; } }
        static float V(float x) { return TestPilot.Speed(x); }
        static float Gy(float x) { return TestPilot.GroundY(x); }
        static Transform F(string n, Func<Transform, bool> f = null) { return TestPilot.Find(n, 60f, f); }
        static bool Near(string n, float x, float r) { return TestPilot.Near(n, x, r); }

        static Setup? S(float from, float ground, float end, params float[] p)
        {
            if (float.IsNaN(ground)) return null;
            return new Setup { from = from, ground = ground, end = end, presses = p };
        }

        static float GroundEndAfter(float x)
        {
            var hits = Physics2D.RaycastAll(new Vector2(x, 40f), Vector2.down, 100f);
            foreach (var h in hits) if (!h.collider.isTrigger && h.collider.name == "Ground") return h.collider.bounds.max.x;
            return float.NaN;
        }

        /// <summary>Orbs (normal or pink) within range of x, sorted by x.</summary>
        static List<Transform> Orbs(float x0, float x1)
        {
            var l = new List<Transform>();
            foreach (Transform t in G.level.transform)
                if ((t.name == "JumpOrb" || t.name == "PinkOrb") && t.position.x >= x0 && t.position.x <= x1) l.Add(t);
            l.Sort((a, b) => a.position.x.CompareTo(b.position.x));
            return l;
        }

        /// <summary>First orb of a 3-orb chain; pinkLast = the trap version.</summary>
        static List<Transform> Chain(bool pinkLast)
        {
            foreach (Transform t in G.level.transform)
            {
                if (t.name != "JumpOrb" || t.position.x < 60f) continue;
                float step = V(t.position.x) * 0.66f;
                if (Orbs(t.position.x - step - 1f, t.position.x - 0.5f).Count > 0) continue;   // not the first
                var c = Orbs(t.position.x - 0.5f, t.position.x + step * 2f + 1f);
                if (c.Count == 3 && (c[2].name == "PinkOrb") == pinkLast) return c;
            }
            return null;
        }

        List<Case> Cases()
        {
            var list = new List<Case>();
            Func<Transform, bool> single = t => Orbs(t.position.x - 15f, t.position.x + 15f).Count == 1;
            Func<Transform, bool> orbGap = t => !Near("CeilingSpikes", t.position.x, 8f) && single(t);
            Func<Transform, bool> orbTrap = t => Near("CeilingSpikes", t.position.x, 8f) && single(t);

            // ---- three orbs over a huge gap, and the pink-orb trap
            foreach (int taps in new[] { 3, 2 })
            {
                int n = taps;
                list.Add(new Case { name = "OrbChain " + n + " taps", expectPass = n == 3, make = () =>
                {
                    var c = Chain(false); if (c == null) return new Setup { ground = float.NaN };
                    float v = V(c[0].position.x), edge = c[0].position.x - v * 0.4f;
                    var pr = new List<float> { edge - 0.9f, 0.4f };
                    for (int i = 0; i < n; i++) { pr.Add(c[i].position.x - 0.7f); pr.Add(0.05f); }
                    var s = S(edge - 8f, Gy(edge - 2f), c[2].position.x + v * 0.82f + 2f, pr.ToArray());   // just past the landing
                    return s ?? new Setup { ground = float.NaN };
                }});
            }
            foreach (bool tapPink in new[] { false, true })
            {
                bool tp = tapPink;
                list.Add(new Case { name = "PinkOrbTrap " + (tp ? "tap all 3 (pink explodes)" : "tap 2, skip pink"), expectPass = !tp, make = () =>
                {
                    var c = Chain(true); if (c == null) return new Setup { ground = float.NaN };
                    float v = V(c[0].position.x), edge = c[0].position.x - v * 0.4f;
                    var pr = new List<float> { edge - 0.9f, 0.4f, c[0].position.x - 0.7f, 0.05f, c[1].position.x - 0.7f, 0.05f };
                    if (tp) { pr.Add(c[2].position.x - 0.7f); pr.Add(0.05f); }
                    var s = S(edge - 8f, Gy(edge - 2f), c[2].position.x + v * 0.16f + 2f, pr.ToArray());   // just past the landing
                    return s ?? new Setup { ground = float.NaN };
                }});
            }

            // ---- jump orb
            foreach (bool tap in new[] { true, false })
            {
                bool tp = tap;
                list.Add(new Case { name = "OrbGap " + (tp ? "jump+tap orb" : "jump only"), expectPass = tp, make = () =>
                {
                    var o = F("JumpOrb", orbGap); if (o == null) return default(Setup?) ?? new Setup { ground = float.NaN };
                    float v = V(o.position.x), edge = o.position.x - v * 0.4f;
                    var s = tp ? S(edge - 8f, Gy(edge - 2f), edge + v + 3f, edge - 0.9f, 0.4f, o.position.x - 0.7f, 0.05f)
                               : S(edge - 8f, Gy(edge - 2f), edge + v + 3f, edge - 0.9f, 0.4f);
                    return s ?? new Setup { ground = float.NaN };
                }});
            }
            foreach (bool tap in new[] { false, true })
            {
                bool tp = tap;
                list.Add(new Case { name = "OrbTrap " + (tp ? "tap orb" : "ignore orb"), expectPass = !tp, make = () =>
                {
                    var o = F("JumpOrb", orbTrap); if (o == null) return new Setup { ground = float.NaN };
                    float v = V(o.position.x), sx = o.position.x - 0.9f;
                    var s = tp ? S(sx - 12f, Gy(sx - 2f), sx + 1.8f + v * 0.5f, sx - v * 0.3f, 0.4f, o.position.x - 0.7f, 0.05f)
                               : S(sx - 12f, Gy(sx - 2f), sx + 1.8f + v * 0.5f, sx - v * 0.3f, 0.4f);
                    return s ?? new Setup { ground = float.NaN };
                }});
            }
            // ---- buttons
            foreach (bool jump in new[] { false, true })
            {
                bool j = jump;
                list.Add(new Case { name = "ButtonDoor " + (j ? "jump over button" : "step on button"), expectPass = !j, make = () =>
                {
                    var b = F("DoorButton"); if (b == null) return new Setup { ground = float.NaN };
                    var d = TestPilot.Find("Door", b.position.x); float v = V(b.position.x);
                    var s = j ? S(b.position.x - 8f, Gy(b.position.x), d.position.x + 3f, b.position.x - 0.5f - v * 0.15f, 0.3f)
                              : S(b.position.x - 8f, Gy(b.position.x), d.position.x + 3f);
                    return s ?? new Setup { ground = float.NaN };
                }});
                list.Add(new Case { name = "ButtonSpikes " + (j ? "jump over button" : "step on button"), expectPass = j, make = () =>
                {
                    var b = F("SpikeButton"); if (b == null) return new Setup { ground = float.NaN };
                    var sp = TestPilot.Find("Spikes", b.position.x); float v = V(b.position.x);
                    float end = sp.position.x + Mathf.CeilToInt((v * 0.85f + 1.5f) / 0.6f) * 0.6f + 1f;
                    var s = j ? S(b.position.x - 8f, Gy(b.position.x), end, b.position.x - 0.5f - v * 0.15f, 0.3f)
                              : S(b.position.x - 8f, Gy(b.position.x), end);
                    return s ?? new Setup { ground = float.NaN };
                }});
            }
            // ---- speed pad
            // SpeedTrap has a short platform after the first gap; SpeedGap has one long gap
            Func<Transform, bool> speedGap = t => { float e = GroundEndAfter(t.position.x); return float.IsNaN(Gy(e + V(t.position.x) * 0.45f + 1f)); };
            foreach (bool use in new[] { true, false })
            {
                bool u = use;
                list.Add(new Case { name = "SpeedGap " + (u ? "use boost" : "jump over pad"), expectPass = u, make = () =>
                {
                    var p = F("SpeedPad", speedGap); if (p == null) return new Setup { ground = float.NaN };
                    float v = V(p.position.x), edge = GroundEndAfter(p.position.x);
                    var s = u ? S(p.position.x - 8f, Gy(p.position.x), edge + v * 0.92f + 2f, edge - 0.7f, 0.4f)
                              : S(p.position.x - 8f, Gy(p.position.x), edge + v * 0.92f + 2f, p.position.x - 0.75f - v * 0.15f, 0.3f, edge - 0.6f, 0.4f);
                    return s ?? new Setup { ground = float.NaN };
                }});
            }
            list.Add(new Case { name = "SpeedTrap use boost (full jumps)", expectPass = false, make = () =>
            {
                var p = F("SpeedPad", t => !speedGap(t)); if (p == null) return new Setup { ground = float.NaN };
                float v = V(p.position.x), e1 = GroundEndAfter(p.position.x);
                float platStart = e1 + v * 0.45f, platEnd = platStart + v * 0.3f + 1.5f;
                var s = S(p.position.x - 8f, Gy(p.position.x), platEnd + v * 0.5f + 2f, e1 - 0.6f, 0.4f, platEnd - 0.6f, 0.4f);
                return s ?? new Setup { ground = float.NaN };
            }});
            list.Add(new Case { name = "SpeedTrap jump over pad", expectPass = true, make = () =>
            {
                var p = F("SpeedPad", t => !speedGap(t)); if (p == null) return new Setup { ground = float.NaN };
                float v = V(p.position.x), e1 = GroundEndAfter(p.position.x);
                float platStart = e1 + v * 0.45f, platEnd = platStart + v * 0.3f + 1.5f;
                var s = S(p.position.x - 8f, Gy(p.position.x), platEnd + v * 0.5f + 2f, p.position.x - 0.75f - v * 0.12f, 0.15f, e1 - 0.6f, 0.4f, platEnd - 0.6f, 0.4f);
                return s ?? new Setup { ground = float.NaN };
            }});
            // ---- wind
            foreach (bool jump in new[] { true, false })
            {
                bool j = jump;
                list.Add(new Case { name = "WindLift " + (j ? "jump into wind" : "no jump"), expectPass = j, make = () =>
                {
                    var w = F("Wind", t => Near("WindBlock", t.position.x, 15f)); if (w == null) return new Setup { ground = float.NaN };
                    var blk = TestPilot.Find("WindBlock", w.position.x);
                    float end = blk.GetComponent<Collider2D>().bounds.max.x + 2f;
                    var s = j ? S(w.position.x - 8f, Gy(w.position.x - 1f), end, w.position.x - 0.3f, 0.4f)
                              : S(w.position.x - 8f, Gy(w.position.x - 1f), end);
                    return s ?? new Setup { ground = float.NaN };
                }});
                list.Add(new Case { name = "WindTrap " + (j ? "jump inside wind" : "jump after wind"), expectPass = !j, make = () =>
                {
                    var w = F("Wind", t => !Near("WindBlock", t.position.x, 15f)); if (w == null) return new Setup { ground = float.NaN };
                    float v = V(w.position.x), right = w.GetComponent<Collider2D>().bounds.max.x;
                    float sx = right + v * 0.7f + 1f;
                    var s = j ? S(w.position.x - 8f, Gy(w.position.x - 1f), sx + 4f, w.position.x + 0.6f, 0.4f, sx - v * 0.3f, 0.4f)
                              : S(w.position.x - 8f, Gy(w.position.x - 1f), sx + 4f, sx - v * 0.3f, 0.4f);
                    return s ?? new Setup { ground = float.NaN };
                }});
            }
            // ---- gravity
            Func<Transform, bool> gravNeed = t => Near("GravityGateDown", t.position.x + 15f, 25f);
            foreach (bool jump in new[] { false, true })
            {
                bool j = jump;
                list.Add(new Case { name = "GravityCeiling " + (j ? "jump over gate" : "take gate"), expectPass = !j, make = () =>
                {
                    var gt = F("GravityGateUp", gravNeed); if (gt == null) return new Setup { ground = float.NaN };
                    var back = TestPilot.Find("GravityGateDown", gt.position.x); float v = V(gt.position.x);
                    float end = back.position.x + v * 0.8f + 1f;
                    var s = j ? S(gt.position.x - 8f, Gy(gt.position.x), end, gt.position.x - 0.4f - v * 0.15f, 0.4f)
                              : S(gt.position.x - 8f, Gy(gt.position.x), end);
                    return s ?? new Setup { ground = float.NaN };
                }});
                list.Add(new Case { name = "GravityTrap " + (j ? "jump over gate" : "take gate"), expectPass = j, make = () =>
                {
                    var gt = F("GravityGateUp", t => !gravNeed(t)); if (gt == null) return new Setup { ground = float.NaN };
                    float v = V(gt.position.x);
                    float end = gt.position.x + v * 1.5f + 4f;
                    var s = j ? S(gt.position.x - 8f, Gy(gt.position.x), end, gt.position.x - 0.4f - v * 0.15f, 0.4f)
                              : S(gt.position.x - 8f, Gy(gt.position.x), end);
                    return s ?? new Setup { ground = float.NaN };
                }});
            }
            // ---- low ceiling
            foreach (float hold in new[] { 0f, 0.08f, 0.15f, 0.4f })
            {
                float hd = hold;
                list.Add(new Case { name = "LowCeiling jump hold " + hd.ToString("0.00") + "s", expectPass = hd < 0.3f, make = () =>
                {
                    var c = F("CeilingSpikes", t => { float gy = Gy(t.position.x + 1f); return !float.IsNaN(gy) && Mathf.Abs(t.position.y - gy - 4.4f) < 0.05f; });
                    if (c == null) return new Setup { ground = float.NaN };
                    float v = V(c.position.x), sx = c.position.x + v * 0.6f;
                    float lead = hd < 0.05f ? 0.13f : (hd < 0.12f ? 0.18f : 0.25f);
                    var s = S(c.position.x - 6f, Gy(sx), sx + 1.2f + v * 0.6f + 1f, sx - v * lead, hd);
                    return s ?? new Setup { ground = float.NaN };
                }});
            }
            return list;
        }

        /// <summary>Bug check: after dying in each case and pressing RETRY, can the runner still jump?</summary>
        public static void BeginRetryCheck()
        {
            Done = false; Report = "running...";
            var go = new GameObject("TestSuite");
            var ts = go.AddComponent<TestSuite>();
            ts.StartCoroutine(ts.RetryCheck());
        }

        IEnumerator RetryCheck()
        {
            var sb = new StringBuilder();
            foreach (var c in Cases())
            {
                if (c.expectPass) continue;   // only the cases that end in a crash
                G.Leave(); G.StartPractice(); G.level.SetInterestRange(-50f, 3000f);
                yield return null; yield return null;
                Setup st = new Setup { ground = float.NaN };
                try { st = c.make(); } catch { }
                if (float.IsNaN(st.ground)) { sb.AppendLine("n/a  " + c.name); continue; }
                TestPilot.Run(st.from, st.ground, st.end, st.presses ?? new float[0]);
                G.level.SetInterestRange(st.from - 30f, st.end + 60f);
                var r = G.runner;
                float t0 = Time.time;
                while (!r.IsDead && Time.time - t0 < 8f) yield return null;
                float flip = r.GravityDir;
                yield return new WaitForSeconds(0.5f);
                foreach (var old in FindObjectsByType<TestPilot>(FindObjectsSortMode.None)) Destroy(old.gameObject);
                G.RestartPractice();                       // = RETRY button
                while (G.Practice != Net.MultiplayerGame.PracticePhase.Running) yield return null;
                yield return new WaitForSeconds(0.3f);
                float y0 = r.transform.position.y;
                GameInput.SimulatePress(0.3f);
                float maxY = y0;
                float t1 = Time.time;
                while (Time.time - t1 < 0.5f) { maxY = Mathf.Max(maxY, r.transform.position.y); yield return null; }
                bool jumped = maxY - y0 > 1f;
                sb.AppendLine((jumped ? "OK   " : "BUG  ") + "after '" + c.name + "' (died flipped=" + (flip < 0) + "): jump height after retry " + (maxY - y0).ToString("0.00")
                    + " grounded=" + r.IsGrounded + " grav=" + r.GravityDir + " gs=" + r.GetComponent<Rigidbody2D>().gravityScale.ToString("0.0"));
            }
            G.Leave();
            Report = sb.ToString();
            Done = true;
            Destroy(gameObject);
        }

        IEnumerator RunAll()
        {
            var sb = new StringBuilder();
            int ok = 0, total = 0;
            float boxChance = G.level.boxChance;
            G.level.boxChance = 0f;   // the track itself is tested here; boxes are tested in BoxCheck
            var all = new List<Case>();
            foreach (var c0 in Cases())
                if (string.IsNullOrEmpty(Only) || c0.name.Contains(Only))
                    for (int k = 0; k < Mathf.Max(1, Repeat); k++) all.Add(c0);
            foreach (var c in all)
            {
                // fresh random track for every case
                G.Leave();
                G.StartPractice();
                G.level.SetInterestRange(-50f, 3000f);
                yield return null;
                yield return null;
                Setup st = new Setup { ground = float.NaN };
                bool err = false;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    if (attempt > 0)
                    {
                        G.Leave(); G.StartPractice(); G.level.SetInterestRange(-50f, 3000f);
                        yield return null; yield return null;
                    }
                    try { st = c.make(); } catch (Exception e) { sb.AppendLine("ERR  " + c.name + ": " + e.Message); err = true; break; }
                    if (!float.IsNaN(st.ground)) break;
                }
                if (err) continue;
                if (float.IsNaN(st.ground)) { sb.AppendLine("n/a  " + c.name + " (not found on 4 tracks)"); continue; }
                // let the practice countdown finish first, so it doesn't reset the runner mid-test
                while (G.Practice != Net.MultiplayerGame.PracticePhase.Running) yield return null;
                TestPilot.Run(st.from, st.ground, st.end, st.presses ?? new float[0]);
                G.level.SetInterestRange(st.from - 30f, st.end + 60f);
                float t0 = Time.time;
                var r = G.runner;
                while (!r.IsDead && r.transform.position.x <= st.end && Time.time - t0 < 8f) yield return null;
                bool passed = !r.IsDead && r.transform.position.x > st.end;
                total++;
                bool good = passed == c.expectPass;
                if (good) ok++;
                sb.AppendLine((good ? "OK   " : "FAIL ") + c.name + " -> " + (passed ? "passed" : "died") + " (v=" + V(st.from).ToString("0.0") + ", at x=" + r.transform.position.x.ToString("0.0") + " y=" + r.transform.position.y.ToString("0.0") + ")");
                yield return new WaitForSeconds(0.2f);
            }
            G.Leave();
            G.level.boxChance = boxChance;
            Report = ok + "/" + total + " as expected\n" + sb;
            Done = true;
            Destroy(gameObject);
        }
    }
}
#endif
