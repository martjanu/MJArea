using UnityEngine;

namespace MJArena
{
    /// <summary>Marks an object that kills the runner on touch (spikes, saws).</summary>
    public class Hazard : MonoBehaviour
    {
        /// <summary>Optional: only dangerous for runners that triggered this switch (spikes raised by a pink button).</summary>
        public TrackSwitch requires;
        /// <summary>Optional: decides per runner (a castle barrel spares whoever was right at its portal when it appeared).</summary>
        public System.Func<RunnerController, bool> armedFor;

        public bool IsArmedFor(RunnerController r)
        {
            return (requires == null || (r != null && r.HasTriggered(requires.Id))) && (armedFor == null || armedFor(r));
        }
    }
}
