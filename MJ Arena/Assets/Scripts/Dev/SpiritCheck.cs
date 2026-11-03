#if UNITY_EDITOR
using System.Collections;
using System.Text;
using UnityEngine;

namespace MJArena.Dev
{
    /// <summary>
    /// The Dark Mage spirit of the castle's finish straight (practice): a mistake-free bot runs the 500 m straight from
    /// its start, `Runs` times taking the boxes and `Runs` times not. Reports, per run, how close the spirit came (the
    /// smallest gap once it was up) and whether it caught the runner (where) or the runner finished.
    /// In Play mode: SpiritCheck.Begin(); read Report when Done.
    /// </summary>
    public class SpiritCheck : MonoBehaviour
    {
        public static bool Done;
        public static string Report = "";
        public static int Runs = 5;

        static Net.MultiplayerGame G { get { return Net.MultiplayerGame.Instance; } }

        public static void Begin()
        {
            PlayerStats.Counting = false;
            Done = false; Report = "running...";
            new GameObject("SpiritCheck").AddComponent<SpiritCheck>().StartCoroutine(FindFirstObjectByType<SpiritCheck>().RunAll());
        }

        IEnumerator RunAll()
        {
            int keepMap = Maps.FullChoice;
            Maps.FullChoice = Maps.CastleFull;
            var sb = new StringBuilder();
            foreach (bool boxes in new[] { false, true })
            {
                float minSum = 0f; int caught = 0, n = 0;
                for (int run = 0; run < Runs; run++)
                {
                    G.Leave();
                    G.StartPractice(false);
                    var L = G.level;
                    yield return null; yield return null;
                    while (G.Practice != Net.MultiplayerGame.PracticePhase.Running) yield return null;
                    L.SetInterestRange(L.XOf(L.FlatFromDistance) - 60f, L.XOf(L.FinishDistance) + 40f);
                    yield return null;
                    FinishSpirit fs = null;
                    for (int w = 0; w < 120 && fs == null; w++) { fs = FindFirstObjectByType<FinishSpirit>(); if (fs == null) yield return null; }
                    if (fs == null) { sb.AppendLine("n/a  no spirit on this track"); continue; }
                    var r = G.runner;
                    TestPilot.Run(fs.chairX - 12f, fs.floorTop, L.XOf(L.FinishDistance) + 20f);
                    foreach (var p in FindObjectsByType<TestPilot>(FindObjectsSortMode.None)) Destroy(p.gameObject);
                    var brain = r.gameObject.AddComponent<BotBrain>();
                    brain.Setup(r, L, BotDifficulty.Normal, 1f, 1000 + run);
                    brain.perfect = true;
                    brain.perfectSkipsBoxes = !boxes;
                    brain.ResetForRun();
                    FinishSpirit.TestTarget = r;
                    float minGap = float.MaxValue, t0 = Time.time;
                    while (r.IsRunning && !r.IsDead && !r.Finished && Time.time - t0 < 60f)
                    {
                        if (fs != null && fs.Chasing) minGap = Mathf.Min(minGap, fs.Gap);
                        yield return null;
                    }
                    bool gotCaught = r.IsDead && r.DeathReason == "spirit";
                    string end = r.Finished ? "finished" : gotCaught ? "CAUGHT at " + r.Distance.ToString("0") + " m" : r.IsDead ? "crashed (" + r.DeathReason + " " + r.DeathBy + ") at " + r.Distance.ToString("0") + " m" : "stopped at " + r.Distance.ToString("0");
                    sb.AppendLine((boxes ? "boxes    " : "no boxes ") + "closest " + (minGap == float.MaxValue ? "-" : minGap.ToString("0.0") + " m") + ", " + end);
                    if (minGap != float.MaxValue) { minSum += minGap; n++; }
                    if (gotCaught) caught++;
                    FinishSpirit.TestTarget = null;
                    Destroy(brain); r.input = null; r.isLocalPlayer = true;
                    yield return new WaitForSeconds(0.2f);
                }
                sb.AppendLine((boxes ? "WITH BOXES" : "NO BOXES") + ": caught " + caught + "/" + Runs + ", closest on average " + (n > 0 ? (minSum / n).ToString("0.0") : "-") + " m\n");
            }
            G.Leave();
            Maps.FullChoice = keepMap;
            Report = sb.ToString();
            Done = true;
            Destroy(gameObject);
        }
    }
}
#endif
