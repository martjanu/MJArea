using System;
using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // =====================================================================
    // Per-player switches (buttons, crumbling platforms).
    // Each player's own runner changes only their own copy of the track.
    // While spectating, the track shows the state of the player being watched
    // (MultiplayerGame sets Mirror from that player's networked switch list).
    // =====================================================================
    public abstract class TrackSwitch : MonoBehaviour
    {
        public static readonly List<TrackSwitch> All = new List<TrackSwitch>();
        /// <summary>While spectating: returns whether the watched player triggered this switch id.</summary>
        public static Func<int, bool> Mirror;
        /// <summary>Raised when our own runner triggers a switch (sent over the network).</summary>
        public static Action<int> Reported;

        [NonSerialized] public int Id;
        [NonSerialized] public bool triggeredByTouch = true;
        public bool LocalTriggered { get; private set; }
        bool shown;

        protected virtual void Awake() { All.Add(this); }
        protected virtual void OnDestroy() { All.Remove(this); }

        public void TriggerLocal()
        {
            if (LocalTriggered) return;
            LocalTriggered = true;
            if (Reported != null) Reported(Id);
        }

        /// <summary>A runner (you or a bot) triggered this. Physics effects are per runner; visuals follow your own runner.</summary>
        public void TriggerBy(RunnerController r)
        {
            if (r == null || r.HasTriggered(Id)) return;
            r.MarkTriggered(Id);
            OnRunnerTriggered(r);
            if (r.isLocalPlayer) TriggerLocal();
        }

        protected virtual void OnRunnerTriggered(RunnerController r) { }

        /// <summary>Second life: the runner comes back before this switch - it works for them again.</summary>
        public void ResetFor(RunnerController r)
        {
            if (r == null) return;
            r.UnmarkTriggered(Id);
            OnRunnerReset(r);
            if (r.isLocalPlayer && Mirror == null) { LocalTriggered = false; }
        }

        protected virtual void OnRunnerReset(RunnerController r) { }

        protected virtual void Update()
        {
            bool want = Mirror != null ? Mirror(Id) : LocalTriggered;
            if (want != shown) { shown = want; Apply(want); }
            Tick();
        }

        protected abstract void Apply(bool on);
        protected virtual void Tick() { }
    }

    /// <summary>Button on the ground. Opens a door (must step on it) or raises spikes (must jump over it).</summary>
    public class ButtonSwitch : TrackSwitch
    {
        public enum Kind { OpenDoor, RaiseSpikes }
        [NonSerialized] public Kind kind;
        [NonSerialized] public Transform cap;        // the button top that moves down
        [NonSerialized] public Transform target;     // door or spike strip
        [NonSerialized] public Collider2D targetCollider;
        [NonSerialized] public float doorTravel = 7f;

        Vector3 capHome;
        readonly System.Collections.Generic.List<Transform> targetVisuals = new System.Collections.Generic.List<Transform>();
        readonly System.Collections.Generic.List<Vector3> targetHome = new System.Collections.Generic.List<Vector3>();
        float targetAmount, wantAmount;

        public void Setup()
        {
            capHome = cap.localPosition;
            // only the drawings move; the collider stays where it is and works per runner
            foreach (Transform t in target) { targetVisuals.Add(t); targetHome.Add(t.localPosition); }
            if (kind == Kind.RaiseSpikes)
            {
                var hz = target.GetComponent<Hazard>();
                if (hz != null) hz.requires = this;   // spikes only hurt runners that pressed this button
                SetAmount(0f);
            }
        }

        protected override void OnRunnerTriggered(RunnerController r)
        {
            // the door opens for whoever pressed the button
            if (kind == Kind.OpenDoor && r.Collider != null && targetCollider != null)
                Physics2D.IgnoreCollision(r.Collider, targetCollider, true);
        }

        protected override void OnRunnerReset(RunnerController r)
        {
            if (kind == Kind.OpenDoor && r.Collider != null && targetCollider != null)
                Physics2D.IgnoreCollision(r.Collider, targetCollider, false);   // the door is shut again for them
        }

        protected override void Apply(bool on)
        {
            wantAmount = on ? 1f : 0f;
            if (cap != null) cap.localPosition = capHome + (on ? new Vector3(0f, -0.12f, 0f) : Vector3.zero);
            if (on) AudioManager.Play(Sfx.Tick, 0.7f, kind == Kind.OpenDoor ? 1.3f : 0.8f);
        }

        void SetAmount(float a)
        {
            for (int i = 0; i < targetVisuals.Count; i++)
            {
                var t = targetVisuals[i];
                if (t == null) continue;
                if (kind == Kind.OpenDoor) t.localPosition = targetHome[i] + Vector3.up * doorTravel * a;
                else t.localScale = new Vector3(1f, Mathf.Lerp(0.12f, 1f, a), 1f);
            }
        }

        protected override void Tick()
        {
            if (Mathf.Approximately(targetAmount, wantAmount)) return;
            targetAmount = Mathf.MoveTowards(targetAmount, wantAmount, Time.deltaTime * 8f);
            SetAmount(targetAmount);
        }
    }

    /// <summary>Glowing ring in the air. Tap while touching it = an extra full jump in mid-air.</summary>
    public class JumpOrb : MonoBehaviour
    {
        public float jumpVelocity = 13f;
        /// <summary>Pink orb: tapping it blows you up (a trap at the end of an orb chain).</summary>
        public bool explosive;
        readonly HashSet<RunnerController> usedBy = new HashSet<RunnerController>();
        float flash;
        Transform ring;

        void Awake() { ring = transform.Find("Ring"); }

        /// <summary>Second life: the runner comes back before this orb - they may use it again.</summary>
        public void ResetFor(RunnerController r) { usedBy.Remove(r); }

        /// <summary>Each runner can use the orb once.</summary>
        public bool TryUse(RunnerController r)
        {
            if (!usedBy.Add(r)) return false;
            if (r.isLocalPlayer) flash = 1f;
            return true;
        }

        void Update()
        {
            if (ring == null) return;
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 3f);
            float s = 1f + Mathf.Sin(Time.time * 5f) * 0.06f + flash * 0.6f;
            ring.localScale = new Vector3(s, s, 1f);
            ring.Rotate(0f, 0f, 90f * Time.deltaTime);
        }
    }

    /// <summary>Arrows on the ground: a short burst of extra speed.</summary>
    public class SpeedPad : MonoBehaviour
    {
        Transform arrows;
        void Awake() { arrows = transform.Find("Arrows"); }
        void Update()
        {
            if (arrows == null) return;
            float x = Mathf.Repeat(Time.time * 1.5f, 0.4f) - 0.2f;
            arrows.localPosition = new Vector3(x, 0f, 0f);
        }
    }

    /// <summary>Column of rising air. Lifts the runner only while they are in the air.</summary>
    public class WindZone2D : MonoBehaviour
    {
        Transform[] streaks;
        float height;

        public void Setup(float h)
        {
            height = h;
            var list = new List<Transform>();
            foreach (Transform t in transform) if (t.name.StartsWith("Streak")) list.Add(t);
            streaks = list.ToArray();
        }

        void Update()
        {
            if (streaks == null) return;
            for (int i = 0; i < streaks.Length; i++)
            {
                var p = streaks[i].localPosition;
                p.y = Mathf.Repeat(p.y + Time.deltaTime * 4f, height);
                streaks[i].localPosition = p;
            }
        }
    }

    /// <summary>Gate that turns gravity upside down (run on the ceiling) or back to normal.</summary>
    public class GravityGate : MonoBehaviour
    {
        [NonSerialized] public bool flipToCeiling = true;
        Transform arrow;
        void Awake() { arrow = transform.Find("Arrow"); }
        void Update()
        {
            if (arrow == null) return;
            float dir = flipToCeiling ? 1f : -1f;
            arrow.localPosition = new Vector3(0f, Mathf.Repeat(Time.time * 1.2f, 0.5f) * dir, 0f);
        }
    }
}
