#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace MJArena.Dev
{
    /// <summary>Editor-only helper for automated play tests: presses jump at given x positions.</summary>
    public class TestPilot : MonoBehaviour
    {
        public RunnerController runner;
        readonly List<Vector2> plan = new List<Vector2>();   // x = position, y = hold seconds
        public readonly List<string> log = new List<string>();

        public static float EndX;

        /// <summary>Puts the runner on the ground at fromX (with the right track speed) and presses at the given x positions.</summary>
        public static string Run(float fromX, float groundY, float endX, params float[] xHoldPairs)
        {
            var game = MJArena.Net.MultiplayerGame.Instance;
            var lv = game.level;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            float ls = (float)typeof(LevelGenerator).GetField("startX", bf).GetValue(lv);
            lv.SetInterestRange(fromX - 40f, fromX + 250f);
            var r = game.runner;
            r.ResetAt(new Vector3(fromX, groundY + 0.95f, 0f));
            typeof(RunnerController).GetField("startX", bf).SetValue(r, ls);
            foreach (var old in FindObjectsByType<TestPilot>(FindObjectsSortMode.None)) Destroy(old.gameObject);
            var p = new GameObject("TestPilot").AddComponent<TestPilot>();
            p.runner = r;
            for (int i = 0; i + 1 < xHoldPairs.Length; i += 2) p.Add(xHoldPairs[i], xHoldPairs[i + 1]);
            EndX = endX;
            r.StartRunning();
            return "speed " + lv.SpeedAt(fromX - ls).ToString("0.0");
        }

        public static string Result()
        {
            var r = MJArena.Net.MultiplayerGame.Instance.runner;
            var p = FindFirstObjectByType<TestPilot>();
            bool passed = r.transform.position.x > EndX;
            return (passed ? "PASSED" : (r.IsDead ? "DIED" : "running")) + " x=" + r.transform.position.x.ToString("0.0") + " y=" + r.transform.position.y.ToString("0.0")
                + " dead=" + r.IsDead + " end=" + EndX.ToString("0.0") + (p != null ? " presses: " + string.Join(", ", p.log.ToArray()) : "");
        }

        public static float Speed(float x)
        {
            var lv = MJArena.Net.MultiplayerGame.Instance.level;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            float ls = (float)typeof(LevelGenerator).GetField("startX", bf).GetValue(lv);
            return lv.SpeedAt(x - ls);
        }

        /// <summary>Top of the ground under x (ignores triggers).</summary>
        public static float GroundY(float x)
        {
            var hits = Physics2D.RaycastAll(new Vector2(x, 40f), Vector2.down, 100f);
            foreach (var h in hits) if (!h.collider.isTrigger && h.collider.name == "Ground") return h.point.y;
            return float.NaN;
        }

        public static Transform Find(string name, float afterX, System.Func<Transform, bool> filter = null)
        {
            Transform best = null;
            foreach (Transform t in MJArena.Net.MultiplayerGame.Instance.level.transform)
                if (t.name == name && t.position.x > afterX && (filter == null || filter(t)) && (best == null || t.position.x < best.position.x)) best = t;
            return best;
        }

        public static bool Near(string name, float x, float range)
        {
            foreach (Transform t in MJArena.Net.MultiplayerGame.Instance.level.transform)
                if (t.name == name && Mathf.Abs(t.position.x - x) < range) return true;
            return false;
        }

        public void Add(float x, float hold) { plan.Add(new Vector2(x, hold)); plan.Sort((a, b) => a.x.CompareTo(b.x)); }

        void Update()
        {
            if (runner == null || plan.Count == 0) return;
            if (runner.transform.position.x >= plan[0].x)
            {
                GameInput.SimulatePress(plan[0].y);
                log.Add("press@" + runner.transform.position.x.ToString("0.0") + " hold " + plan[0].y);
                plan.RemoveAt(0);
            }
        }
    }
}
#endif
