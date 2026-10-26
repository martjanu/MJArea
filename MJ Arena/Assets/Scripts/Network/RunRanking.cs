using System.Collections.Generic;

namespace MJArena.Net
{
    /// <summary>How a runner's run ended, best first when sorted descending.</summary>
    public enum RunOutcome { Left = 0, Crashed = 1, Standing = 2, Finished = 3 }

    /// <summary>One runner's result, ready to be ranked.</summary>
    public struct RunScore
    {
        public int index;            // caller's own id (position in its player list)
        public RunOutcome outcome;
        public float value;          // Finished: crossing time in seconds (lower wins); Crashed: distance (higher wins)
        public int place;            // filled in by Rank: 0 = first
    }

    /// <summary>
    /// Run placing shared by online matches (MatchState) and bot matches (BotMatch).
    /// Compares outcome first, then time or distance, so no precision is lost
    /// (packing everything into one big float, like 1e9 - time, rounds crossings together).
    /// </summary>
    public static class RunRanking
    {
        /// <summary>Sorts best first and sets each place. Crashes within sameDistance metres, or
        /// crossings within sameSeconds, share a place. Runners who left never share one.</summary>
        public static void Rank(List<RunScore> scores, float sameDistance, float sameSeconds)
        {
            scores.Sort(Compare);
            int place = 0;
            for (int i = 0; i < scores.Count; i++)
            {
                var s = scores[i];
                if (i == 0 || !SameMoment(scores[i - 1], s, sameDistance, sameSeconds)) place = i;
                s.place = place;
                scores[i] = s;
            }
        }

        static int Compare(RunScore a, RunScore b)
        {
            if (a.outcome != b.outcome) return b.outcome.CompareTo(a.outcome);
            int c = 0;
            if (a.outcome == RunOutcome.Finished) c = a.value.CompareTo(b.value);
            else if (a.outcome == RunOutcome.Crashed) c = b.value.CompareTo(a.value);
            return c != 0 ? c : a.index.CompareTo(b.index);   // stable order for equal results
        }

        static bool SameMoment(RunScore a, RunScore b, float sameDistance, float sameSeconds)
        {
            if (a.outcome != b.outcome || a.outcome == RunOutcome.Left) return false;
            if (a.outcome == RunOutcome.Finished) return System.Math.Abs(a.value - b.value) < sameSeconds;
            if (a.outcome == RunOutcome.Crashed) return System.Math.Abs(a.value - b.value) < sameDistance;
            return true;   // more than one still standing: equal
        }
    }
}
