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

        IEnumerator Run()
        {
            float boxChance = G.level.boxChance;
            G.level.boxChance = 0f;
            var r = G.runner;
            float h = 0f;

            // normal jump height for reference
            yield return FreshRun();
            yield return JumpHeight(0.45f, v => h = v);
            float normal = h;
            Check("normal jump", normal > 2f && normal < 3f, "height " + normal.ToString("0.00"));

            // super / tiny jumps
            yield return FreshRun();
            r.ApplyEffect(BoxEffect.HighJumps);
            yield return JumpHeight(0.45f, v => h = v);
            Check("super jump ~x2 height", Mathf.Abs(h / normal - 2f) < 0.25f, "height " + h.ToString("0.00") + " (x" + (h / normal).ToString("0.00") + "), jumps left " + r.EffectJumpsLeft);

            yield return FreshRun();
            r.ApplyEffect(BoxEffect.LowJumps);
            yield return JumpHeight(0.45f, v => h = v);
            Check("tiny jump ~x0.5 height", Mathf.Abs(h / normal - 0.5f) < 0.12f, "height " + h.ToString("0.00") + " (x" + (h / normal).ToString("0.00") + "), jumps left " + r.EffectJumpsLeft);
            yield return JumpHeight(0.45f, v => h = v);
            yield return JumpHeight(0.45f, v => h = v);
            yield return JumpHeight(0.45f, v => h = v);
            Check("tiny jumps end after 3", r.Effect == BoxEffect.None && h > 2f, "4th jump " + h.ToString("0.00") + ", effect " + r.Effect);

            // speed
            yield return FreshRun();
            float baseSpeed = r.CurrentSpeed;
            r.ApplyEffect(BoxEffect.Fast);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Check("speed x2", Mathf.Abs(r.CurrentSpeed / baseSpeed - 2f) < 0.1f, r.CurrentSpeed.ToString("0.0") + " vs " + baseSpeed.ToString("0.0"));
            r.ApplyEffect(BoxEffect.Slow);
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Check("slow x0.5 (and it replaced speed)", Mathf.Abs(r.CurrentSpeed / baseSpeed - 0.5f) < 0.06f, r.CurrentSpeed.ToString("0.0") + " vs " + baseSpeed.ToString("0.0"));

            // same arc in space at any speed: full-jump height and length don't change
            foreach (var eff in new[] { BoxEffect.Fast, BoxEffect.Slow })
            {
                yield return FreshRun();
                r.ApplyEffect(eff);
                float x0 = 0f, len = 0f;
                while (!r.IsGrounded) yield return new WaitForFixedUpdate();
                x0 = r.transform.position.x;
                yield return JumpHeight(eff == BoxEffect.Fast ? 0.25f : 1f, v => h = v);
                len = r.transform.position.x - x0;
                Check((eff == BoxEffect.Fast ? "speed x2" : "slow") + ": full jump same height", Mathf.Abs(h / normal - 1f) < 0.1f, "height " + h.ToString("0.00") + " vs " + normal.ToString("0.00") + ", length " + len.ToString("0.0") + " m");
            }

            // points: +1, +2, +3, +4, +5, +5 ... per box this run; DOUBLE POINTS doubles that box's points
            yield return FreshRun();
            {
                var got = new System.Collections.Generic.List<int>();
                foreach (var e in new[] { BoxEffect.Shield, BoxEffect.Fog, BoxEffect.HighJumps, BoxEffect.Slow, BoxEffect.Shield, BoxEffect.Shield })
                { r.OpenBox(e); got.Add(r.LastBoxPoints); }
                Check("box points 1,2,3,4,5,5", string.Join(",", got.ConvertAll(i => i.ToString()).ToArray()) == "1,2,3,4,5,5" && r.BonusPoints == 20,
                    "got " + string.Join(",", got.ConvertAll(i => i.ToString()).ToArray()) + " total " + r.BonusPoints);
                Check("new box replaces the effect", r.Effect == BoxEffect.Shield, "effect " + r.Effect);
                r.OpenBox(BoxEffect.DoublePoints);
                Check("DOUBLE POINTS doubles that box", r.LastBoxPoints == 10 && r.BonusPoints == 30 && r.Effect == BoxEffect.None,
                    "+" + r.LastBoxPoints + " total " + r.BonusPoints + ", effect " + r.Effect);
            }
            yield return FreshRun();
            Check("points start again next run", r.BonusPoints == 0 && r.BoxesTaken == 0, "bonus " + r.BonusPoints);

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
                System.Func<Transform, bool> flatSpikes = t =>
                {
                    var hz = t.GetComponent<Hazard>();
                    if (hz == null || hz.requires != null) return false;   // button spikes are harmless until armed
                    float gy = TestPilot.GroundY(t.position.x - 1f);
                    if (float.IsNaN(gy) || Mathf.Abs(gy - t.position.y) > 0.05f) return false;
                    for (float dx = -6f; dx <= 4f; dx += 0.5f)
                    {
                        float g2 = TestPilot.GroundY(t.position.x + dx);
                        if (float.IsNaN(g2) || Mathf.Abs(g2 - gy) > 0.05f) return false;   // flat ground, no gap or step
                    }
                    var hits = Physics2D.OverlapBoxAll(new Vector2(t.position.x, gy + 1.2f), new Vector2(12f, 2f), 0f);
                    foreach (var hcol in hits) if (!hcol.isTrigger && hcol.name != "Ground") return false;   // no walls / blocks
                    return true;
                };
                var sp = TestPilot.Find("Spikes", 30f, flatSpikes);
                if (sp == null) { Check("shield vs spikes", false, "no spikes found"); continue; }
                float end = sp.position.x + 3f;
                TestPilot.Run(sp.position.x - 6f, TestPilot.GroundY(sp.position.x - 1f), end);
                if (shield) r.ApplyEffect(BoxEffect.Shield);
                float t0 = Time.time;
                while (!r.IsDead && r.transform.position.x < end && Time.time - t0 < 4f) yield return new WaitForFixedUpdate();
                bool passed = !r.IsDead && r.transform.position.x >= end;
                Check(shield ? "shield: run through spikes" : "no shield: spikes kill", passed == shield,
                    (passed ? "passed" : "died") + ", effect after " + r.Effect);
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
                int bonus0 = r.BonusPoints;
                BoxEffect got = BoxEffect.None; bool fired = false;
                System.Action<BoxEffect> h2 = e => { got = e; fired = true; };
                r.BoxTaken += h2;
                float t0 = Time.time;
                while (!fired && Time.time - t0 < 2f) yield return new WaitForFixedUpdate();
                r.BoxTaken -= h2;
                Check("running into a box opens it (+1 for the first)", fired && box.TakenBy(r) && r.BonusPoints - bonus0 == (got == BoxEffect.DoublePoints ? 2 : 1), "got " + got + " +" + (r.BonusPoints - bonus0));
            }

            // pink orb explodes when tapped (the chain trap is tested in TestSuite too)
            G.level.boxChance = boxChance;
            G.Leave();
            Report = ok + "/" + total + "\n" + log;
            Done = true;
            Destroy(gameObject);
        }
    }
}
#endif
