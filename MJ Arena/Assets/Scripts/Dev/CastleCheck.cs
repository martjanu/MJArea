#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace MJArena.Dev
{
    /// <summary>
    /// Editor-only play test of the DARK MAGE CASTLE 2.5 km gadgets (chandeliers, book, lever + shelf, barrels,
    /// mirrors, doors, bats, bridge, chasms), each the right way and the wrong way. Sets Maps.FullChoice to the
    /// castle while it runs (and back after). In Play mode: CastleCheck.Begin(); read Report when Done.
    /// </summary>
    public class CastleCheck : MonoBehaviour
    {
        public static bool Done;
        public static string Report = "";
        /// <summary>Run only cases whose name contains this (null = all).</summary>
        public static string Only;

        static Net.MultiplayerGame G { get { return Net.MultiplayerGame.Instance; } }
        static LevelGenerator L { get { return G.level; } }

        public static void Begin()
        {
            PlayerStats.Counting = false;
            Done = false; Report = "running...";
            var go = new GameObject("CastleCheck");
            go.AddComponent<CastleCheck>().StartCoroutine(go.GetComponent<CastleCheck>().RunAll());
        }

        /// <summary>How a case is run: presses at x (TestPilot) or a perfect bot (forced option, 0 = its own pick).</summary>
        class Setup { public float from, ground, end; public float[] presses; public bool bot; public int option; }

        class Case
        {
            public string name;
            public Func<Setup> make;                  // null = nothing of the kind on this track
            public Func<RunnerController, Watch, string> judge;   // null result = as expected, else what went wrong
        }

        /// <summary>What happened during a case.</summary>
        class Watch { public bool died, cursed, warped; public float maxY = -99f, minY = 99f, startY; public string reason = ""; }

        static Transform Find(string name, Func<Transform, bool> f = null)
        {
            Transform best = null;
            foreach (Transform t in L.transform)
                if (t.name == name && L.DistanceOf(t.position.x) > 40f && L.DistanceOf(t.position.x) < 1950f && (f == null || f(t)) && (best == null || t.position.x < best.position.x)) best = t;
            return best;
        }

        static float Floor(Transform t) { return L.GhostFloorAt(t.position.x, t.position.y + 0.3f); }
        static float V(float x) { return TestPilot.Speed(x); }

        static Setup Bot(float from, float ground, float end, int option = 0) { return new Setup { from = from, ground = ground, end = end, bot = true, option = option }; }
        static Setup Press(float from, float ground, float end, params float[] p) { return new Setup { from = from, ground = ground, end = end, presses = p }; }

        static string Alive(RunnerController r, Watch w) { return w.died ? "died (" + w.reason + ")" : null; }
        static string Dies(RunnerController r, Watch w) { return w.died ? null : "survived"; }

        List<Case> Cases()
        {
            var list = new List<Case>();
            Func<Transform, bool> up = t => t.GetComponent<Chandelier>().up, across = t => !t.GetComponent<Chandelier>().up;

            list.Add(new Case { name = "Chandelier UP: grab + throw (bot)", make = () =>
            {
                var c = Find("Chandelier", up); if (c == null) return null;
                var ch = c.GetComponent<Chandelier>();
                return Bot(c.position.x - 10f, ch.floorTop, ch.targetFrom + 12f, 2);
            }, judge = (r, w) => w.died ? "died (" + w.reason + ")" : (r.transform.position.y < L.GhostFloorAt(r.transform.position.x, 99f) - 0.5f || w.maxY - w.startY < 6.5f ? "not on the floor above (maxY +" + (w.maxY - w.startY).ToString("0.0") + ")" : null) });
            list.Add(new Case { name = "Chandelier UP: stay below (bot)", make = () =>
            {
                var c = Find("Chandelier", up); if (c == null) return null;
                var ch = c.GetComponent<Chandelier>();
                return Bot(c.position.x - 10f, ch.floorTop, ch.targetFrom + 12f, 1);
            }, judge = (r, w) => w.died ? "died (" + w.reason + ")" : (w.maxY - w.startY > 4f ? "went up" : null) });
            list.Add(new Case { name = "Chandelier ACROSS: grab + throw (bot)", make = () =>
            {
                var c = Find("Chandelier", across); if (c == null) return null;
                var ch = c.GetComponent<Chandelier>();
                return Bot(c.position.x - V(c.position.x) * 0.8f - 2f, ch.floorTop, ch.targetFrom + 6f);
            }, judge = Alive });
            list.Add(new Case { name = "Chandelier ACROSS: grab, never let go (drops)", make = () =>
            {
                var c = Find("Chandelier", across); if (c == null) return null;
                var ch = c.GetComponent<Chandelier>();
                float px = c.position.x, v = V(px);
                return Press(px - v * 0.8f - 2f, ch.floorTop, ch.targetFrom + 6f, px - 0.5f - v * 0.22f, 0.42f);
            }, judge = Dies });
            list.Add(new Case { name = "Chandelier ACROSS: plain jump at the edge", make = () =>
            {
                var c = Find("Chandelier", across); if (c == null) return null;
                var ch = c.GetComponent<Chandelier>();
                float px = c.position.x;
                return Press(px - V(px) * 0.8f - 2f, ch.floorTop, ch.targetFrom + 6f, px - 0.6f, 0.42f);   // too late for the ring: over the edge
            }, judge = Dies });

            list.Add(new Case { name = "Magic book: run onto it (frog, then on)", make = () =>
            {
                var b = Find("MagicBook"); if (b == null) return null;
                return Press(b.position.x - 5f, Floor(b), b.position.x + 4f);
            }, judge = (r, w) => w.died ? "died (" + w.reason + ")" : (!w.cursed ? "not cursed" : null) });
            list.Add(new Case { name = "Magic book: jump it (bot)", make = () =>
            {
                var b = Find("MagicBook"); if (b == null) return null;
                return Bot(b.position.x - 5f, Floor(b), b.position.x + 4f);
            }, judge = (r, w) => w.died ? "died (" + w.reason + ")" : (w.cursed ? "cursed" : null) });

            foreach (int opt in new[] { 1, 2 })
            {
                int o = opt;
                list.Add(new Case { name = o == 1 ? "Lever: hop into it, shelf opens (bot)" : "Shelf: jump onto it (bot)", make = () =>
                {
                    var lv = Find("Lever"); if (lv == null) return null;
                    var sh = TestPilot.Find("Bookshelf", lv.position.x);
                    return Bot(lv.position.x - 12f, lv.position.y - 2.75f, sh.position.x + 6f, o);
                }, judge = Alive });
            }
            list.Add(new Case { name = "Shelf: no lever, no jump (hits it)", make = () =>
            {
                var lv = Find("Lever"); if (lv == null) return null;
                var sh = TestPilot.Find("Bookshelf", lv.position.x);
                return Press(lv.position.x - 12f, lv.position.y - 2.75f, sh.position.x + 6f);
            }, judge = Dies });

            list.Add(new Case { name = "Barrels: hop each (bot)", make = () =>
            {
                var b = Find("Barrel"); if (b == null) return null;
                var cb = b.GetComponent<CastleBarrel>();
                return Bot(cb.x0 - 1.8f, cb.floorY, cb.x1 + 4f);
            }, judge = Alive });
            list.Add(new Case { name = "Barrels: no jumping (hit)", make = () =>
            {
                var b = Find("Barrel"); if (b == null) return null;
                var cb = b.GetComponent<CastleBarrel>();
                return Press(cb.x0 - 1.8f, cb.floorY, cb.x1 + 4f);
            }, judge = Dies });

            Func<CastleMirror.Kind, Func<Transform, bool>> mk = k => t => t.GetComponent<CastleMirror>().kind == k;
            list.Add(new Case { name = "Lottery mirror (bot reads the colour)", make = () =>
            {
                var m = Find("Mirror", t => t.GetComponent<CastleMirror>().kind != CastleMirror.Kind.Lane); if (m == null) return null;
                return Bot(m.position.x - 11f, m.position.y, m.position.x + 8f);
            }, judge = Alive });
            list.Add(new Case { name = "Green mirror: run in (+20 m)", make = () =>
            {
                var m = Find("Mirror", mk(CastleMirror.Kind.Forward)); if (m == null) return null;
                return Press(m.position.x - 11f, m.position.y, m.position.x + 22f);
            }, judge = (r, w) => w.died ? "died (" + w.reason + ")" : (!w.warped ? "not moved" : null) });
            list.Add(new Case { name = "Red mirror: run in (-10 m, then on)", make = () =>
            {
                var m = Find("Mirror", mk(CastleMirror.Kind.Back)); if (m == null) return null;
                return Press(m.position.x - 11f, m.position.y, m.position.x + 4f);
            }, judge = (r, w) => w.died ? "died (" + w.reason + ")" : (!w.warped ? "not moved" : null) });
            list.Add(new Case { name = "Blue mirror: run in (other floor)", make = () =>
            {
                var m = Find("Mirror", mk(CastleMirror.Kind.Lane)); if (m == null) return null;
                return Press(m.position.x - 10f, m.position.y, m.position.x + 6f);
            }, judge = (r, w) => w.died ? "died (" + w.reason + ")" : (Mathf.Abs(r.transform.position.y - w.startY) < 5f ? "same floor" : null) });

            list.Add(new Case { name = "Two doors: the torch door (bot)", make = () =>
            {
                var d = Find("CastleDoorLow"); if (d == null) return null;
                var tall = TestPilot.Find("CastleDoorTall", d.position.x);
                return Bot(d.position.x - 15f, d.position.y, tall.position.x + 3f);
            }, judge = (r, w) => w.died ? "died (" + w.reason + ")" : (!w.warped ? "no shortcut" : null) });

            list.Add(new Case { name = "Bats: run under, then jump (bot)", make = () =>
            {
                var b = Find("Bats"); if (b == null) return null;
                var bc = b.GetComponent<BoxCollider2D>();
                return Bot(b.position.x - bc.size.x * 0.5f - 12f, b.position.y - 2.75f, b.position.x + bc.size.x * 0.5f + 10f);
            }, judge = Alive });
            list.Add(new Case { name = "Bats: full jump under them (hit)", make = () =>
            {
                var b = Find("Bats"); if (b == null) return null;
                var bc = b.GetComponent<BoxCollider2D>();
                float x0 = b.position.x - bc.size.x * 0.5f;
                return Press(x0 - 12f, b.position.y - 2.75f, x0 + bc.size.x + 1f, x0 - V(x0) * 0.15f, 0.42f);
            }, judge = Dies });

            list.Add(new Case { name = "Crumbling bridge: run across (bot)", make = () =>
            {
                var s = Find("CrumbleStone"); if (s == null) return null;
                return Bot(s.position.x - 12f, s.position.y + 0.25f, s.position.x + 14f);
            }, judge = Alive });

            list.Add(new Case { name = "Spike pit: jump it (bot)", make = () =>
            {
                var p = Find("PitFloor", t => TestPilot.Find("CrumbleStone", t.position.x - 15f) == null || Mathf.Abs(TestPilot.Find("CrumbleStone", t.position.x - 15f).position.x - t.position.x) > 12f); if (p == null) return null;
                var bc = p.GetComponent<BoxCollider2D>();
                float e0 = p.position.x - bc.size.x * 0.5f;
                if (TestPilot.Near("Chandelier", e0, 6f)) return null;
                return Bot(e0 - 4f, L.baseGroundY, e0 + bc.size.x + 6f);
            }, judge = Alive });
            return list;
        }

        IEnumerator RunAll()
        {
            int keepMap = Maps.FullChoice;
            float keepBoxes = L.boxChance;
            Maps.FullChoice = Maps.CastleFull;
            var sb = new StringBuilder();
            int ok = 0, total = 0;
            foreach (var c in Cases())
            {
                if (!string.IsNullOrEmpty(Only) && !c.name.Contains(Only)) continue;
                Setup st = null;
                for (int attempt = 0; attempt < 6 && st == null; attempt++)
                {
                    G.Leave();
                    L.boxChance = 0f;
                    G.StartPractice(false);
                    L.SetInterestRange(-50f, 3000f);
                    yield return null; yield return null;
                    try { st = c.make(); } catch (Exception e) { sb.AppendLine("ERR  " + c.name + ": " + e.Message); break; }
                }
                if (st == null) { sb.AppendLine("n/a  " + c.name); continue; }
                while (G.Practice != Net.MultiplayerGame.PracticePhase.Running) yield return null;
                var r = G.runner;
                TestPilot.Run(st.from, st.ground, st.end, st.presses ?? new float[0]);
                L.SetInterestRange(st.from - 30f, st.end + 60f);
                BotBrain brain = null;
                if (st.bot)
                {
                    brain = r.gameObject.AddComponent<BotBrain>();
                    brain.Setup(r, L, BotDifficulty.Normal, 1f, 1234);
                    brain.perfect = true;
                    brain.perfectSkipsBoxes = true;
                    brain.forceOption = st.option;
                    brain.ResetForRun();
                }
                var w = new Watch { startY = r.transform.position.y };
                Action<string> onDied = why => { w.died = true; w.reason = why; };
                r.Died += onDied;
                float t0 = Time.time, lastX = r.transform.position.x;
                while (!w.died && r.transform.position.x <= st.end && Time.time - t0 < 12f)
                {
                    float x = r.transform.position.x;
                    if (Mathf.Abs(x - lastX) > 6f) w.warped = true;
                    lastX = x;
                    if (r.Stun == StunKind.Cursed || r.CursedByBook) w.cursed = true;
                    w.maxY = Mathf.Max(w.maxY, r.transform.position.y);
                    yield return null;
                }
                if (Mathf.Abs(r.transform.position.x - lastX) > 6f) w.warped = true;   // moved past the end line in one go
                r.Died -= onDied;
                if (brain != null) { Destroy(brain); r.input = null; r.isLocalPlayer = true; }
                bool reached = !w.died && r.transform.position.x > st.end;
                string bad = c.judge(r, w);
                if (bad == null && !w.died && !reached) bad = "stuck at x=" + r.transform.position.x.ToString("0.0");
                total++;
                if (bad == null) ok++;
                sb.AppendLine((bad == null ? "OK   " : "FAIL ") + c.name + (bad != null ? " -> " + bad : "") + " (d=" + L.DistanceOf(st.from).ToString("0") + " m, x=" + r.transform.position.x.ToString("0.0") + " y=" + r.transform.position.y.ToString("0.0") + ")");
                yield return new WaitForSeconds(0.2f);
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
