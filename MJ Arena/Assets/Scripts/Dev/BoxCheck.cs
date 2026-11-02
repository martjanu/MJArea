#if UNITY_EDITOR
using System.Collections;
using System.Text;
using UnityEngine;

namespace MJArena.Dev
{
    /// <summary>Editor-only: checks every mystery box effect in Practice. BoxCheck.Begin(); read Report when Done.</summary>
    public class BoxCheck : MonoBehaviour
    {
        public static bool Done;
        public static string Report = "";

        static Net.MultiplayerGame G { get { return Net.MultiplayerGame.Instance; } }
        readonly StringBuilder log = new StringBuilder();
        int ok, total;

        public static void Begin()
        {
            PlayerStats.Counting = false;   // test runs never go into the player's statistics
            Done = false; Report = "running...";
            var go = new GameObject("BoxCheck");
            var b = go.AddComponent<BoxCheck>();
            b.StartCoroutine(b.Run());
        }

        void Check(string name, bool good, string info)
        {
            total++; if (good) ok++;
            log.AppendLine((good ? "OK   " : "FAIL ") + name + "  " + info);
        }

        IEnumerator FreshRun()
        {
            foreach (var old in FindObjectsByType<TestPilot>(FindObjectsSortMode.None)) Destroy(old.gameObject);
            G.Leave();
            G.StartPractice();
            G.level.SetInterestRange(-50f, 3000f);
            yield return null; yield return null;
            while (G.Practice != Net.MultiplayerGame.PracticePhase.Running) yield return null;
            yield return new WaitForFixedUpdate();
        }

        IEnumerator JumpHeight(float hold, System.Action<float> result)
        {
            var r = G.runner;
            while (!r.IsGrounded) yield return new WaitForFixedUpdate();
            float y0 = r.transform.position.y, max = y0;
            GameInput.SimulatePress(hold);
            float t = Time.time;
            while (Time.time - t < 1.4f && !r.IsDead)
            {
                max = Mathf.Max(max, r.transform.position.y);
                yield return new WaitForFixedUpdate();
                if (Time.time - t > 0.3f && r.IsGrounded) break;
            }
            result(max - y0);
        }

        /// <summary>Spikes on long flat ground with nothing else around.</summary>
        static bool FlatSpikes(Transform t)
        {
            var hz = t.GetComponent<Hazard>();
            if (hz == null || hz.requires != null) return false;   // button spikes are harmless until armed
            float gy = TestPilot.GroundY(t.position.x - 1f);
            if (float.IsNaN(gy) || Mathf.Abs(gy - t.position.y) > 0.05f) return false;
            for (float dx = -14f; dx <= 4f; dx += 0.5f)
            {
                float g2 = TestPilot.GroundY(t.position.x + dx);
                if (float.IsNaN(g2) || Mathf.Abs(g2 - gy) > 0.05f) return false;   // flat ground, no gap or step
            }
            var hits = Physics2D.OverlapBoxAll(new Vector2(t.position.x - 4f, gy + 1.2f), new Vector2(20f, 2f), 0f);
            foreach (var hcol in hits)
            {
                if (hcol.transform.IsChildOf(t)) continue;
                if (!hcol.isTrigger && hcol.name != "Ground") return false;   // no walls / blocks
                if (hcol.GetComponentInParent<Hazard>() != null || hcol.GetComponentInParent<MysteryBox>() != null) return false;
            }
            return true;
        }

        /// <summary>A plain pit (2-8 m wide) with flat, empty ground before and after it.</summary>
        static bool FindPit(float fromX, out float ps, out float pe, out float gy)
        {
            ps = pe = gy = 0f;
            for (float x = fromX; x < fromX + 1500f; x += 0.25f)
            {
                float a = TestPilot.GroundY(x - 0.25f);
                if (float.IsNaN(a) || !float.IsNaN(TestPilot.GroundY(x))) continue;
                float e = x;
                while (e < x + 12f && float.IsNaN(TestPilot.GroundY(e))) e += 0.25f;
                float w = e - x;
                float b = TestPilot.GroundY(e + 0.3f);
                if (w < 3.5f || w > 10f || float.IsNaN(b)) continue;
                bool flat = true;
                for (float dx = -8f; dx <= -0.5f && flat; dx += 0.5f) { float g = TestPilot.GroundY(x + dx); flat = !float.IsNaN(g) && Mathf.Abs(g - a) < 0.05f; }
                for (float dx = 0.5f; dx <= 5f && flat; dx += 0.5f) { float g = TestPilot.GroundY(e + dx); flat = !float.IsNaN(g) && Mathf.Abs(g - b) < 0.05f; }
                if (!flat) continue;
                bool clear = true;
                foreach (var c in Physics2D.OverlapBoxAll(new Vector2((x - 8f + e + 5f) * 0.5f, Mathf.Max(a, b) + 2.5f), new Vector2(e + 13f - x, 6f), 0f))
                {
                    if (c.name == "Ground") continue;
                    if (c.GetComponentInParent<RunnerController>() != null || c.GetComponentInParent<MysteryBox>() != null) continue;
                    clear = false; break;
                }
                foreach (var c in Physics2D.OverlapBoxAll(new Vector2((x + e) * 0.5f, a), new Vector2(e - x + 20f, 40f), 0f))
                    if (c.GetComponentInParent<MovingPlatform>() != null || c.name == "FloatingPlatform") { clear = false; break; }
                if (!clear) continue;
                ps = x; pe = e; gy = a;
                return true;
            }
            return false;
        }

        /// <summary>Runs the checks; if one throws, the rest are skipped but the box chance is still
        /// restored and Done set (otherwise boxes stay off for the whole editor session).</summary>
        IEnumerator Run()
        {
            float boxChance = G.level.boxChance;
            G.level.boxChance = 0f;
            var checks = Checks();
            while (true)
            {
                object step;
                try
                {
                    if (!checks.MoveNext()) break;
                    step = checks.Current;
                }
                catch (System.Exception e)
                {
                    log.AppendLine("ERR  stopped: " + e.Message);
                    total++;
                    break;
                }
                yield return step;
            }
            if (G != null)
            {
                G.level.boxChance = boxChance;
                G.Leave();
            }
            Report = ok + "/" + total + "\n" + log;
            Done = true;
            Destroy(gameObject);
        }

        IEnumerator Checks()
        {
            var r = G.runner;
            float h = 0f;

            // normal jump height for reference
            yield return FreshRun();
            yield return JumpHeight(0.45f, v => h = v);
            float normal = h;
            Check("normal jump", normal > 2f && normal < 3f, "height " + normal.ToString("0.00"));

            // a new box replaces the effect, but a shield stays on top of it; boxes give no points
            yield return FreshRun();
            r.OpenBox(BoxEffect.Fog);
            r.OpenBox(BoxEffect.Shield);
            r.OpenBox(BoxEffect.DoubleJump);
            Check("new box replaces the effect, shield stays", r.Effect == BoxEffect.DoubleJump && r.HasShield && r.BoxesTaken == 3,
                "effect " + r.Effect + ", shield " + r.HasShield + ", boxes " + r.BoxesTaken);

            // double jump
            yield return FreshRun();
            r.ApplyEffect(BoxEffect.DoubleJump);
            {
                while (!r.IsGrounded) yield return new WaitForFixedUpdate();
                float y0 = r.transform.position.y, max = y0;
                GameInput.SimulatePress(0.45f);
                float t = Time.time; bool second = false;
                while (Time.time - t < 1.6f && !r.IsDead)
                {
                    if (!second && Time.time - t > 0.5f) { GameInput.SimulatePress(0.45f); second = true; }
                    max = Mathf.Max(max, r.transform.position.y);
                    yield return new WaitForFixedUpdate();
                }
                Check("double jump in the air", max - y0 > normal + 1.2f, "height " + (max - y0).ToString("0.00"));
            }

            // teleport
            yield return FreshRun();
            {
                float x0 = r.transform.position.x;
                r.ApplyEffect(BoxEffect.Teleport);
                float jumped = r.transform.position.x - x0;
                yield return new WaitForSeconds(0.25f);
                Check("teleport +25 m onto safe ground", jumped >= 25f && jumped < 40f && !r.IsDead && r.IsGrounded,
                    "moved " + jumped.ToString("0.0") + " m, alive " + !r.IsDead + ", grounded " + r.IsGrounded);
            }

            // shield vs spikes, and without it
            foreach (bool shield in new[] { true, false })
            {
                yield return FreshRun();
                var sp = TestPilot.Find("Spikes", 30f, FlatSpikes);
                if (sp == null) { Check("shield vs spikes", false, "no spikes found"); continue; }
                float end = sp.position.x + 3f;
                TestPilot.Run(sp.position.x - 6f, TestPilot.GroundY(sp.position.x - 1f), end);
                if (shield) r.ApplyEffect(BoxEffect.Shield);
                float t0 = Time.time;
                while (!r.IsDead && r.transform.position.x < end && Time.time - t0 < 4f) yield return new WaitForFixedUpdate();
                bool passed = !r.IsDead && r.transform.position.x >= end;
                Check(shield ? "shield: run through spikes" : "no shield: spikes kill", passed == shield,
                    (passed ? "passed" : "died") + ", shield after " + r.HasShield);
            }

            // shield vs a closed door (jump over the green button)
            yield return FreshRun();
            {
                var b = TestPilot.Find("DoorButton", 30f);
                if (b == null) Check("shield: break a closed door", false, "no door found");
                else
                {
                    var d = TestPilot.Find("Door", b.position.x);
                    float v = TestPilot.Speed(b.position.x);
                    TestPilot.Run(b.position.x - 8f, TestPilot.GroundY(b.position.x), d.position.x + 3f, b.position.x - 0.5f - v * 0.15f, 0.3f);
                    r.ApplyEffect(BoxEffect.Shield);
                    float t0 = Time.time;
                    while (!r.IsDead && r.transform.position.x < d.position.x + 3f && Time.time - t0 < 5f) yield return new WaitForFixedUpdate();
                    Check("shield: break a closed door", !r.IsDead && r.transform.position.x >= d.position.x + 3f, (r.IsDead ? "died" : "passed"));
                }
            }

            // a real box on the track: running into it opens it
            yield return FreshRun();
            {
                var mk = typeof(LevelGenerator).GetMethod("MakeMysteryBox", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var box = (MysteryBox)mk.Invoke(G.level, new object[] { new Vector2(r.transform.position.x + 4f, r.transform.position.y) });
                BoxEffect got = BoxEffect.None; bool fired = false;
                System.Action<BoxEffect> h2 = e => { got = e; fired = true; };
                r.BoxTaken += h2;
                float t0 = Time.time;
                while (!fired && Time.time - t0 < 2f) yield return new WaitForFixedUpdate();
                r.BoxTaken -= h2;
                Check("running into a box opens it", fired && box.TakenBy(r) && r.BoxesTaken == 1, "got " + got);
            }

            // second life: crash into spikes -> back 10 m, alive, effect gone; the next crash is for real
            yield return FreshRun();
            {
                var sp = TestPilot.Find("Spikes", 30f, FlatSpikes);
                if (sp == null) Check("second life", false, "no spikes found");
                else
                {
                    TestPilot.Run(sp.position.x - 6f, TestPilot.GroundY(sp.position.x - 1f), sp.position.x + 3f);
                    r.ApplyEffect(BoxEffect.SecondLife);
                    bool saved = false; float xHit = 0f, xBack = 0f;
                    System.Action<BoxEffect> sv = e => { saved = true; xBack = r.transform.position.x; };
                    r.Saved += sv;
                    float t0 = Time.time;
                    while (!saved && !r.IsDead && Time.time - t0 < 3f) { xHit = r.transform.position.x; yield return new WaitForFixedUpdate(); }
                    r.Saved -= sv;
                    yield return new WaitForSeconds(0.3f);
                    bool aliveAfter = !r.IsDead;
                    Check("second life: back before the spikes, alive", saved && aliveAfter && xHit - xBack > 2f && xHit - xBack < 16f && r.Effect == BoxEffect.None,
                        "saved " + saved + ", back " + (xHit - xBack).ToString("0.0") + " m, alive " + aliveAfter + ", effect " + r.Effect);
                    t0 = Time.time;
                    while (!r.IsDead && Time.time - t0 < 4f) yield return new WaitForFixedUpdate();
                    Check("second life is used up", r.IsDead, r.IsDead ? "died the 2nd time" : "still alive");
                }
            }

            // second life also catches a fall into a pit
            yield return FreshRun();
            {
                float ps, pe, gy;
                if (!FindPit(r.transform.position.x + 20f, out ps, out pe, out gy)) Check("second life vs pit", false, "no pit");
                else
                {
                    TestPilot.Run(ps - 8f, gy, pe + 6f);
                    r.ApplyEffect(BoxEffect.SecondLife);
                    bool saved = false;
                    System.Action<BoxEffect> sv = e => saved = true;
                    r.Saved += sv;
                    float t0 = Time.time;
                    while (!saved && !r.IsDead && Time.time - t0 < 3f) yield return new WaitForFixedUpdate();
                    r.Saved -= sv;
                    yield return new WaitForSeconds(0.2f);
                    Check("second life vs pit", saved && !r.IsDead && r.transform.position.x < ps, "saved " + saved + ", x " + (r.transform.position.x - ps).ToString("0.0") + " from the pit");
                }
            }

            // second life at a closed door: come back BEFORE the button (not between button and door)
            yield return FreshRun();
            {
                var b = TestPilot.Find("DoorButton", 30f);
                if (b == null) Check("second life: door -> respawn before the button", false, "no door found");
                else
                {
                    var d = TestPilot.Find("Door", b.position.x);
                    float v = TestPilot.Speed(b.position.x);
                    // jump over the button so the door stays shut, crash into it
                    TestPilot.Run(b.position.x - 8f, TestPilot.GroundY(b.position.x), d.position.x + 3f, b.position.x - 0.5f - v * 0.15f, 0.3f);
                    r.ApplyEffect(BoxEffect.SecondLife);
                    bool saved = false; float xBack = 0f;
                    System.Action<BoxEffect> sv = e => { saved = true; xBack = r.transform.position.x; };
                    r.Saved += sv;
                    float t0 = Time.time;
                    while (!saved && !r.IsDead && Time.time - t0 < 5f) yield return new WaitForFixedUpdate();
                    r.Saved -= sv;
                    Check("second life: door -> respawn before the button", saved && xBack < b.position.x - 2f && !r.IsDead,
                        "saved " + saved + ", respawn " + (xBack - b.position.x).ToString("0.0") + " m from the button (door at +" + (d.position.x - b.position.x).ToString("0.0") + ")");
                    // now just run: step on the button, the door must open for us again
                    if (saved)
                    {
                        foreach (var old in FindObjectsByType<TestPilot>(FindObjectsSortMode.None)) Destroy(old.gameObject);
                        t0 = Time.time;
                        while (!r.IsDead && r.transform.position.x < d.position.x + 3f && Time.time - t0 < 6f) yield return new WaitForFixedUpdate();
                        Check("second life: door opens on the retry", !r.IsDead && r.transform.position.x >= d.position.x + 3f, r.IsDead ? "died at " + (r.transform.position.x - d.position.x).ToString("0.0") + " from the door" : "passed");
                    }
                }
            }

            // speed boost: 50% faster, and back to normal after the next box
            yield return FreshRun();
            {
                while (!r.IsGrounded) yield return new WaitForFixedUpdate();
                float v0 = r.CurrentSpeed;
                r.ApplyEffect(BoxEffect.SpeedBoost);
                yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                float v1 = r.CurrentSpeed;
                r.ApplyEffect(BoxEffect.Fog);
                yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                float v2 = r.CurrentSpeed;
                Check("speed boost x1.2, gone with the next box", Mathf.Abs(v1 / v0 - 1.2f) < 0.03f && Mathf.Abs(v2 / v0 - 1f) < 0.03f,
                    v0.ToString("0.00") + " -> " + v1.ToString("0.00") + " -> " + v2.ToString("0.00"));
            }

            // freeze: taken in the air -> frozen only on landing; 4 s stuck (no jumping), then free
            yield return FreshRun();
            {
                while (!r.IsGrounded) yield return new WaitForFixedUpdate();
                GameInput.SimulatePress(0.45f);
                yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                bool airborne = !r.IsGrounded;
                r.ApplyEffect(BoxEffect.Freeze);
                yield return new WaitForFixedUpdate();
                bool notYet = !r.IsFrozen && airborne;
                float t0 = Time.time;
                while (!r.IsFrozen && Time.time - t0 < 2f) yield return new WaitForFixedUpdate();
                float xFroze = r.transform.position.x, tFroze = Time.time;
                yield return new WaitForSeconds(1f);
                GameInput.SimulatePress(0.45f);   // must not jump out
                yield return new WaitForSeconds(0.5f);
                bool stayed = r.IsFrozen && Mathf.Abs(r.transform.position.x - xFroze) < 0.05f;
                string stayInfo = "frozen " + r.IsFrozen + " drift " + (r.transform.position.x - xFroze).ToString("0.00") + " grounded " + r.IsGrounded;
                while (r.IsFrozen && Time.time - tFroze < 6f) yield return new WaitForFixedUpdate();
                float dur = Time.time - tFroze;
                yield return new WaitForSeconds(0.3f);
                Check("freeze: on landing, 4 s stuck, then runs again", notYet && stayed && Mathf.Abs(dur - BoxEffects.FreezeSeconds) < 0.25f && r.Effect == BoxEffect.None && r.CurrentSpeed > 1f && !r.IsDead,
                    "froze on landing " + notYet + ", stayed put " + stayed + " (" + stayInfo + "), " + dur.ToString("0.00") + " s, after: effect " + r.Effect + " speed " + r.CurrentSpeed.ToString("0.0"));
            }

        }
    }
}
#endif
