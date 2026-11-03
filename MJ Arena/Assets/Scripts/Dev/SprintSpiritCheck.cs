#if UNITY_EDITOR
using System.Collections;
using System.Text;
using MJArena.Net;
using UnityEngine;

namespace MJArena.Dev
{
    /// <summary>
    /// The castle's finish straight with its Dark Mage spirit, 3 bots in a bot match: they start together at the
    /// straight's start, the spirit chases each of them, they take boxes (lightning and soap hit each other too).
    /// Per run and bot: finished or caught (where), and how close its spirit came. In Play mode:
    /// SprintSpiritCheck.Begin(); read Report when Done.
    /// </summary>
    public class SprintSpiritCheck : MonoBehaviour
    {
        public static bool Done;
        public static string Report = "";
        public static int Runs = 8;

        static Net.MultiplayerGame G { get { return Net.MultiplayerGame.Instance; } }

        public static void Begin()
        {
            PlayerStats.Counting = false;
            Done = false; Report = "running...";
            new GameObject("SprintSpiritCheck").AddComponent<SprintSpiritCheck>().StartCoroutine(FindFirstObjectByType<SprintSpiritCheck>().RunAll());
        }

        IEnumerator RunAll()
        {
            int keepMap = Maps.FullChoice;
            Maps.FullChoice = Maps.CastleFull;
            LevelGenerator.CastleNewEverywhere = true;
            FinishSpirit.ChaseEveryone = true;
            BotMatch.NoLastStanding = true;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var sb = new StringBuilder();
            int caught = 0, finished = 0, total = 0, allSafe = 0, allCaught = 0;
            float closestSum = 0f; int closestN = 0;
            for (int run = 0; run < Runs; run++)
            {
                G.Leave();
                yield return null;
                G.StartBotMatch(3, 10, BotDifficulty.Normal);
                var bm = G.Bots;
                while (bm.CurrentPhase != BotMatch.Phase.Running) yield return null;
                var L = G.level;
                L.SetInterestRange(-50f, L.XOf(L.FinishDistance) + 40f);
                FinishSpirit fs = null;
                for (int w = 0; w < 300 && fs == null; w++) { fs = FindFirstObjectByType<FinishSpirit>(); if (fs == null) yield return null; }
                if (fs == null) { sb.AppendLine("run " + (run + 1) + ": no spirit"); continue; }
                float startX = (float)typeof(LevelGenerator).GetField("startX", bf).GetValue(L);
                bm.Me.Runner.Die("cap");   // (you sit this one out)
                int i = 0;
                foreach (var p in bm.Players)
                {
                    if (!p.IsBot) continue;
                    p.Runner.ResetAt(new Vector3(fs.chairX - 14f - i * 2f, fs.floorTop + 0.95f, 0f), startX);
                    p.Runner.StartRunning();
                    p.Brain.ResetForRun();
                    i++;
                }
                float t0 = Time.time;
                while (Time.time - t0 < 70f)
                {
                    bool any = false;
                    foreach (var p in bm.Players) if (p.IsBot && p.Runner.IsRunning && !p.Runner.IsDead && !p.Runner.Finished) any = true;
                    if (!any) break;
                    yield return null;
                }
                var line = new StringBuilder("run " + (run + 1) + ": ");
                int runCaught = 0;
                foreach (var p in bm.Players)
                {
                    if (!p.IsBot) continue;
                    var r = p.Runner;
                    float c = fs.ClosestOf(r);
                    bool got = r.IsDead && r.DeathReason == "spirit";
                    total++;
                    if (got) { caught++; runCaught++; } else if (r.Finished) finished++;
                    if (!float.IsNaN(c)) { closestSum += c; closestN++; }
                    line.Append(p.Name + " " + (r.Finished ? "FINISHED" : got ? "caught@" + r.Distance.ToString("0") : r.IsDead ? "crashed(" + r.DeathReason + ")@" + r.Distance.ToString("0") : "?")
                        + " closest " + (float.IsNaN(c) ? "-" : c.ToString("0.0")) + " m   ");
                }
                if (runCaught == 0) allSafe++;
                if (runCaught == 3) allCaught++;
                sb.AppendLine(line.ToString());
            }
            G.Leave();
            Maps.FullChoice = keepMap;
            LevelGenerator.CastleNewEverywhere = false;
            FinishSpirit.ChaseEveryone = false;
            BotMatch.NoLastStanding = false;
            Report = "caught " + caught + "/" + total + ", finished " + finished + "/" + total + ", runs with nobody caught " + allSafe + "/" + Runs
                + ", everyone caught " + allCaught + "/" + Runs + ", closest on average " + (closestN > 0 ? (closestSum / closestN).ToString("0.0") : "-") + " m\n" + sb;
            Done = true;
            Destroy(gameObject);
        }
    }
}
#endif
