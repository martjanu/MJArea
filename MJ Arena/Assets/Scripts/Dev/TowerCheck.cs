#if UNITY_EDITOR
using System.Collections;
using System.Text;
using UnityEngine;

namespace MJArena.Dev
{
    /// <summary>
    /// The library tower (practice castle): on a few tracks a pilot jumps into the first chandelier and lets go
    /// whenever the throw would reach the next one (or the ledge). Expected: up on the ledge, alive. Also: holding on
    /// to the first one (never letting go) ends in the spikes. In Play mode: TowerCheck.Begin(); read Report when Done.
    /// </summary>
    public class TowerCheck : MonoBehaviour, IRunnerInput
    {
        public static bool Done;
        public static string Report = "";

        static Net.MultiplayerGame G { get { return Net.MultiplayerGame.Instance; } }

        RunnerController r;
        float jumpAt;
        bool letGo, press;
        float holdUntil;

        public static void Begin()
        {
            PlayerStats.Counting = false;
            Done = false; Report = "running...";
            new GameObject("TowerCheck").AddComponent<TowerCheck>().StartCoroutine(FindFirstObjectByType<TowerCheck>().RunAll());
        }

        public bool PressedThisFrame() { bool p = press; press = false; return p; }
        public bool IsHeld() { return Time.time < holdUntil; }

        void FixedUpdate()
        {
            if (r == null || !r.IsRunning) return;
            if (r.Hanging == null)
            {
                if (jumpAt > 0f && r.transform.position.x >= jumpAt && r.IsGrounded) { press = true; holdUntil = Time.time + 0.42f; jumpAt = -1f; }
                return;
            }
            if (letGo && r.ThrowWouldLand()) { press = true; holdUntil = Time.time + 0.05f; }
        }

        IEnumerator RunAll()
        {
            int keepMap = Maps.FullChoice;
            Maps.FullChoice = Maps.CastleFull;
            var sb = new StringBuilder();
            int ok = 0, total = 0;
            for (int run = 0; run < 8; run++)
            {
                bool hold = run % 4 == 3;   // every 4th: never let go
                G.Leave();
                G.StartPractice(false);
                var L = G.level;
                L.SetInterestRange(-50f, 3000f);
                yield return null; yield return null;
                while (G.Practice != Net.MultiplayerGame.PracticePhase.Running) yield return null;
                Transform lib = null;
                foreach (Transform t in L.transform) if (t.name == "Library") lib = t;
                if (lib == null) { sb.AppendLine("n/a  no tower on this track"); continue; }
                Chandelier first = null;
                foreach (var c in Chandelier.All) if (c != null && c.swingOnly && (first == null || c.Ring.y < first.Ring.y)) first = c;
                float v = TestPilot.Speed(first.Ring.x), from = first.Ring.x - v * 1.5f;
                float top = first.Ring.y - 3.9f;
                r = G.runner;
                TestPilot.Run(from, top, from + 400f);
                foreach (var p in FindObjectsByType<TestPilot>(FindObjectsSortMode.None)) Destroy(p.gameObject);
                r.input = this;
                jumpAt = first.Ring.x - 0.5f - v * 0.22f;
                letGo = !hold;
                L.SetInterestRange(from - 30f, from + 150f);
                bool died = false; string why = "";
                System.Action<string> onDied = s => { died = true; why = s + " " + r.DeathBy; };
                r.Died += onDied;
                float t0 = Time.time, maxY = -99f, ledgeX = first.targetFrom;
                int grabs = 0; Chandelier was = null;
                while (!died && Time.time - t0 < 25f && !(r.transform.position.x > ledgeX + 3f && r.IsGrounded))
                {
                    if (r.Hanging != null && r.Hanging != was) { grabs++; was = r.Hanging; }
                    maxY = Mathf.Max(maxY, r.transform.position.y);
                    yield return null;
                }
                r.Died -= onDied;
                r.input = null; r.isLocalPlayer = true;
                bool up = !died && r.transform.position.x > ledgeX + 3f;
                bool good = hold ? died : up;
                total++; if (good) ok++;
                sb.AppendLine((good ? "OK   " : "FAIL ") + (hold ? "never let go (dies)" : "climb") + ": d=" + L.DistanceOf(first.Ring.x).ToString("0")
                    + " grabs " + grabs + ", top y " + maxY.ToString("0.0") + (died ? ", died (" + why + ")" : "") + ", at x-ledge " + (r.transform.position.x - ledgeX).ToString("0.0") + " y " + r.transform.position.y.ToString("0.0"));
                yield return new WaitForSeconds(0.2f);
            }
            G.Leave();
            Maps.FullChoice = keepMap;
            r = null;
            Report = ok + "/" + total + " as expected\n" + sb;
            Done = true;
            Destroy(gameObject);
        }
    }
}
#endif
