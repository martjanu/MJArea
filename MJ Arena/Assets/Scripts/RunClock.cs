using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Time since the local run started. Moving obstacles use it, so every player
    /// sees the same obstacle timing relative to their own start.
    /// </summary>
    public static class RunClock
    {
        static float startTime;

        public static float Now { get { return Time.time - startTime; } }

        public static void Restart()
        {
            startTime = Time.time;
        }
    }
}
