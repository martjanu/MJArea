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
            /// <summary>Built on the "more action" castle (practice) - with its chases on when `chase`.</summary>
            public bool action, chase;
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

            // ---- the "more action" castle (docs/design/CASTLE_ACTION_PLAN.md)
            Func<Transform, bool> chainStart = t =>
            {
                var c = t.GetComponent<Chandelier>();
                // (the library tower's zigzag is a chain too, but its swing-only throws are checked by Dev/TowerCheck)
                if (c.next == null || c.swingOnly) return false;
                foreach (var o in Chandelier.All) if (o != null && o.next == c) return false;
                return true;
            };
            list.Add(new Case { name = "ACTION Chandelier chain (bot)", action = true, make = () =>
            {
                var c = Find("Chandelier", chainStart); if (c == null) return null;
                var ch = c.GetComponent<Chandelier>();
                var last = ch; while (last.next != null) last = last.next;
                return Bot(c.position.x - V(c.position.x) * 0.8f - 2f, ch.floorTop, last.targetFrom + 6f);
            }, judge = Alive });
            list.Add(new Case { name = "ACTION Chandelier chain: hold on to the first (drops)", action = true, make = () =>
            {
                var c = Find("Chandelier", chainStart); if (c == null) return null;
                var ch = c.GetComponent<Chandelier>();
                var last = ch; while (last.next != null) last = last.next;
                float px = c.position.x, v = V(px);
                return Press(px - v * 0.8f - 2f, ch.floorTop, last.targetFrom + 6f, px - 0.5f - v * 0.22f, 0.42f);
            }, judge = (r, w) => w.died || r.transform.position.y < w.startY - 3f ? null : "made it across" });
            Func<Transform, Transform> cubeOne = cube =>
            {
                Transform best = null;
                foreach (Transform t in L.transform)
                    if (t.name == "CastleWall" && t.position.x < cube.position.x && t.position.x > cube.position.x - 15f && Mathf.Abs(t.GetComponent<BoxCollider2D>().size.y - 1.5f) < 0.01f) best = t;
                return best;
            };
            foreach (int opt in new[] { 2, 1 })
            {
                int o = opt;
                list.Add(new Case { name = o == 2 ? "ACTION Brick cubes: climb (bot)" : "ACTION Brick cubes: stay below (bot)", action = true, make = () =>
                {
                    var cube = Find("CastleCube", t => cubeOne(t) != null) ?? Find("CrumbleStone", t => cubeOne(t) != null && t.position.y > L.baseGroundY + 1f);
                    if (cube == null) return null;
                    var c1 = cubeOne(cube);
                    float x0 = c1.position.x - c1.GetComponent<BoxCollider2D>().size.x * 0.5f;
                    return Bot(x0 - V(x0) * 0.8f - 1f, c1.position.y - 0.75f, cube.position.x + 22f, o);
                }, judge = (r, w) => w.died ? "died (" + w.reason + ")" : ((w.maxY - w.startY > 6f) != (o == 2) ? (o == 2 ? "didn't get up" : "went up") : null) });
            }
            // a chase's escape is a blue mirror on its floor just ahead (run in: option 1), else a way up (option 2)
            Func<CastleChase, bool> mirrorEscape = c =>
            {
                foreach (var m in CastleMirror.All)
                    if (m != null && m.kind == CastleMirror.Kind.Lane && Mathf.Abs(m.transform.position.y - c.floorTop) < 0.5f
                        && m.transform.position.x > c.triggerX && m.transform.position.x < c.triggerX + V(c.triggerX) * 4f) return true;
                return false;
            };
            foreach (bool esc in new[] { true, false })
            {
                bool e = esc;
                list.Add(new Case { name = e ? "ACTION Boulder chase: escape up (bot)" : "ACTION Boulder chase: stay below (caught)", action = true, chase = true, make = () =>
                {
                    var ch = Find("BoulderChase"); if (ch == null) return null;
                    var c = ch.GetComponent<CastleChase>();
                    int opt = mirrorEscape(c) == e ? 1 : 2;   // escape: into the mirror (1) / up the chandelier or cubes (2)
                    return Bot(c.triggerX + 0.5f, c.floorTop, c.triggerX + V(c.triggerX) * 10f, opt);   // (bots don't know the new hazards yet: start right at it)
                }, judge = e ? (Func<RunnerController, Watch, string>)Alive : (r, w) => w.died && w.reason == "crushed" ? null : (w.died ? "died (" + w.reason + ")" : "not caught") });
            }
            list.Add(new Case { name = "ACTION Spirit chase: keep to the floor (caught)", action = true, chase = true, make = () =>
            {
                var ch = Find("SpiritChase"); if (ch == null) return null;
                var c = ch.GetComponent<CastleChase>();
                return Bot(c.triggerX + 0.5f, c.floorTop, c.triggerX + V(c.triggerX) * 13f, 2);   // jumps the hole / the mirror
            }, judge = (r, w) => w.died && w.reason == "spirit" ? null : (w.died ? "died (" + w.reason + ")" : "not caught") });
            list.Add(new Case { name = "ACTION Spirit chase: into the mirror down (bot)", action = true, chase = true, make = () =>
            {
                var ch = Find("SpiritChase", t => mirrorEscape(t.GetComponent<CastleChase>())); if (ch == null) return null;
                var c = ch.GetComponent<CastleChase>();
                return Bot(c.triggerX + 0.5f, c.floorTop, c.triggerX + V(c.triggerX) * 10f, 1);
            }, judge = (r, w) => w.died ? "died (" + w.reason + ")" : (r.transform.position.y > w.startY - 3f ? "still up there" : null) });
            list.Add(new Case { name = "ACTION Platform + chandelier over spikes (bot)", action = true, make = () =>
            {
                var p = Find("Pillar"); if (p == null) return null;
                var bc = p.GetComponent<BoxCollider2D>();
                float p0 = p.position.x - bc.size.x * 0.5f, top = p.position.y + bc.size.y * 0.5f, v = V(p0);
                var ch = TestPilot.Find("Chandelier", p0);
                return Bot(p0 - Mathf.Max(1.6f, v * 0.28f) - 1.6f, top, ch.GetComponent<Chandelier>().targetFrom + 6f);
            }, judge = Alive });
            list.Add(new Case { name = "ACTION Platform + chandelier: throw right away (falls short)", action = true, make = () =>
            {
                var p = Find("Pillar"); if (p == null) return null;
                var bc = p.GetComponent<BoxCollider2D>();
                float p0 = p.position.x - bc.size.x * 0.5f, top = p.position.y + bc.size.y * 0.5f, v = V(p0);
                var ch = TestPilot.Find("Chandelier", p0);
                float px = ch.position.x, e0 = p0 - Mathf.Max(1.6f, v * 0.28f);
                // onto the platform, into the ring, then a tap during the first forward swing (no swing back)
                return Press(e0 - 1.6f, top, ch.GetComponent<Chandelier>().targetFrom + 6f, e0 - 0.35f, 0.15f, px - 0.5f - v * 0.22f, 0.42f, px + 1.8f, 0.05f);
            }, judge = (r, w) => w.died || r.transform.position.y < w.startY - 3f ? null : "made it across" });
            foreach (bool high in new[] { true, false })
            {
                bool hi = high;
                list.Add(new Case { name = hi ? "ACTION High fireballs: no jumping (pass under)" : "ACTION Low fireballs: no jumping (hit)", action = true, make = () =>
                {
                    var f = Find("Fireball", t => (t.GetComponent<CastleBarrel>().lift > 1.5f) == hi); if (f == null) return null;
                    var b = f.GetComponent<CastleBarrel>();
                    return Press(b.x0 - 1.8f, b.floorY, b.x1 + 4f);
                }, judge = hi ? (Func<RunnerController, Watch, string>)Alive : Dies });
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
            foreach (var c in Cases())
            {
                if (!string.IsNullOrEmpty(Only) && !c.name.Contains(Only)) continue;
                for (int tryRun = 0; tryRun < 4; tryRun++)
                {
                    Setup st = null;
                    LevelGenerator.CastleActionInPractice = c.action;
                    CastleChase.Enabled = c.chase;
                    for (int attempt = 0; attempt < 6 && st == null; attempt++)
                    {
                        G.Leave();
                        L.boxChance = 0f;
                        G.StartPractice(false);
                        L.SetInterestRange(-50f, 3000f);
                        yield return null; yield return null;
                        try { st = c.make(); } catch (Exception e) { sb.AppendLine("ERR  " + c.name + ": " + e.Message); break; }
                    }
                    if (st == null) { sb.AppendLine("n/a  " + c.name); break; }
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
                    while (!w.died && r.transform.position.x <= st.end && Time.time - t0 < 16f)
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
                    // an ACTION case whose bot ran into one of the new hazards it isn't taught yet (practice only): another track
                    if (bad != null && c.action && tryRun < 3 && w.died && (w.reason == "hazard" || w.reason == "wall" || w.reason == "fell")) { yield return null; continue; }
                    total++;
                    if (bad == null) ok++;
                    sb.AppendLine((bad == null ? "OK   " : "FAIL ") + c.name + (bad != null ? " -> " + bad : "") + " (d=" + L.DistanceOf(st.from).ToString("0") + " m, x=" + r.transform.position.x.ToString("0.0") + " y=" + r.transform.position.y.ToString("0.0") + ")");
                    yield return new WaitForSeconds(0.2f);
                    break;
                }
            }
            G.Leave();
            L.boxChance = keepBoxes;
            Maps.FullChoice = keepMap;
            LevelGenerator.CastleActionInPractice = true;
            CastleChase.Enabled = true;
            Report = ok + "/" + total + " as expected\n" + sb;
            Done = true;
            Destroy(gameObject);
        }
    }
}
#endif
