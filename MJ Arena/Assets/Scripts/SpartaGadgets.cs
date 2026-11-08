using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// A PHALANX BLOCK (SPARTA's shield road): a row of hoplites marching in place, the top rim of their shields is the
    /// floor you run on. It bobs 1.4 <-> 1.8 m on the music's beat (one step every 2 beats, the same global clock for
    /// everyone). Jumping while it rises = PHALANX PUSH (the hoplites heave you: a jump 40 % higher). Running into its
    /// front from the ground is a bump (SoftWall), not a crash.
    /// </summary>
    public class PhalanxBlock : MonoBehaviour
    {
        public const float RimLow = 1.4f, RimHigh = 1.8f;   // (a full jump tops out at ~2.4 m: you must get onto it from the road)
        /// <summary>The jump speed on a PHALANX PUSH: sqrt(1.4) = 40 % higher.</summary>
        public const float PushFactor = 1.183f;
        public float length, baseY;
        Rigidbody2D body;
        LineRenderer rim;
        Color rimColor;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            var r = transform.Find("Rim");
            if (r != null) { rim = r.GetComponent<LineRenderer>(); }
            rimColor = SpartaLook.BronzeGlow;
        }

        static float StepAt(float clock) { return Mathf.Repeat(clock / SpartaLook.Step, 1f); }

        /// <summary>The rim's lift (0 .. 0.5 m) at this clock: up in the first half of a step, down in the second.</summary>
        public static float Lift(float clock)
        {
            float t = StepAt(clock);
            float k = t < 0.5f ? Mathf.SmoothStep(0f, 1f, t * 2f) : Mathf.SmoothStep(1f, 0f, (t - 0.5f) * 2f);
            return k * (RimHigh - RimLow);
        }

        /// <summary>Rising right now: a jump from it is a PHALANX PUSH.</summary>
        public static bool Rising { get { return StepAt(RunClock.Now) < 0.5f; } }

        /// <summary>The rim's height above the road now.</summary>
        public float RimNow { get { return RimLow + Lift(RunClock.Now); } }

        void FixedUpdate()
        {
            if (body != null) body.MovePosition(new Vector2(transform.position.x, baseY + Lift(RunClock.Now)));
        }

        void Update()
        {
            if (body == null) transform.position = new Vector3(transform.position.x, baseY + Lift(RunClock.Now), 0f);
            if (rim == null) return;
            // the rims brighten while the shields rise: that's when to jump
            float glow = Rising ? 2.6f : 1.2f;
            var c = NeonDraw.Hdr(rimColor, glow);
            rim.sharedMaterial = NeonDraw.GetMaterial(c);
        }
    }

    /// <summary>Something you bump into instead of crashing (a phalanx block's front, a wicker wall): a 1 s stun and
    /// pushed back 2.5 m (room to jump it).</summary>
    public class SoftWall : MonoBehaviour
    {
        public float stun = 0.6f, knock = 3.2f;
        /// <summary>A phalanx front: instead of a knock back the hoplites haul you up onto their shields once the stun
        /// is over (a gap between two blocks is too short to run up and jump - it must never be a trap).</summary>
        public bool liftOnto;
    }

    /// <summary>
    /// The front rank's spears on a phalanx block (moves with it): a 4-beat cycle, lowered 2 beats (deadly, at 0.6 m over
    /// the rim: jump them) and raised 2 beats (safe: run under). The tips glint a beat before they come down.
    /// </summary>
    public class SpearHedge : MonoBehaviour, ITimedHazard
    {
        public float phase;
        public float depth = 2f;
        Transform lowered, raised, glint;
        float lastC = -1f;

        void OnDestroy() { TimedHazards.All.Remove(this); }
        float CycleAt(float clock) { return Mathf.Repeat(clock / (SpartaLook.Beat * 4f) + phase, 1f); }
        public float FromX { get { return transform.position.x - 0.35f; } }
        public float ToX { get { return transform.position.x + depth; } }
        public float FloorY { get { return transform.position.y; } }
        /// <summary>For the bots' look-ahead: the lowered spears' box (0.33 .. 0.88 m over the rim).</summary>
        public bool Hits(Rect body, float clock)
        {
            if (CycleAt(clock) >= 0.5f) return false;
            float y = transform.position.y;
            return body.xMax > FromX && body.xMin < ToX && body.yMax > y + 0.33f && body.yMin < y + 0.88f;
        }

        void Awake()
        {
            TimedHazards.All.Add(this);
            lowered = transform.Find("Lowered");
            raised = transform.Find("Raised");
            glint = transform.Find("Glint");
            var hz = GetComponent<Hazard>();
            if (hz != null) hz.armedFor = r => Down;
        }

        float Cycle { get { return CycleAt(RunClock.Now); } }
        /// <summary>Lowered right now (only then they kill).</summary>
        public bool Down { get { return Cycle < 0.5f; } }

        void Update()
        {
            bool down = Down;
            if (lowered != null && lowered.gameObject.activeSelf != down) lowered.gameObject.SetActive(down);
            if (raised != null && raised.gameObject.activeSelf == down) raised.gameObject.SetActive(!down);
            // the tell: a glint on the tips in the last beat before they come down
            float c = Cycle;
            if (glint != null) glint.gameObject.SetActive(c >= 0.75f);
            if (lastC >= 0f && lastC < 0.75f && c >= 0.75f && SpartaSound.Near(transform.position.x, 16f)) SpartaSound.Play(Sfx.PassHedge, Sfx.SpScrape, 0.45f);
            lastC = c;
        }
    }

    /// <summary>
    /// A hot spring vent (Thermopylae, "the hot gates"): bubbles 1 s, a scalding steam column 1.6 m tall for 1 s, rests
    /// 2 s. Pass while it rests, or jump the column (a full jump clears it). On the global clock.
    /// </summary>
    public class HotVent : MonoBehaviour, ITimedHazard
    {
        public const float Cycle = 4f, Height = 1.6f, Width = 1.2f;   // (a full jump clears the column: an auto-runner cannot wait)
        public float phase;
        LineRenderer steam, mouth;
        float nextBubble, lastT = -1f;

        void OnDestroy() { TimedHazards.All.Remove(this); }
        public float FromX { get { return transform.position.x - Width * 0.5f + 0.1f; } }
        public float ToX { get { return transform.position.x + Width * 0.5f - 0.1f; } }
        public float FloorY { get { return transform.position.y; } }
        /// <summary>For the bots' look-ahead: the steam column while it blows.</summary>
        public bool Hits(Rect body, float clock)
        {
            float t = Mathf.Repeat(clock + phase * Cycle, Cycle);
            if (t < 1f || t >= 2f) return false;
            return body.xMax > FromX && body.xMin < ToX && body.yMin < transform.position.y + Height;
        }

        void Awake()
        {
            TimedHazards.All.Add(this);
            var s = transform.Find("Steam");
            if (s != null) steam = s.GetComponent<LineRenderer>();
            var m = transform.Find("Mouth");
            if (m != null) mouth = m.GetComponent<LineRenderer>();
            var hz = GetComponent<Hazard>();
            if (hz != null) hz.armedFor = r => Steaming;
        }

        float T { get { return Mathf.Repeat(RunClock.Now + phase * Cycle, Cycle); } }
        public bool Bubbling { get { float t = T; return t < 1f; } }
        public bool Steaming { get { float t = T; return t >= 1f && t < 2f; } }

        void Update()
        {
            float t = T;
            if (lastT >= 0f && lastT > t && SpartaSound.Near(transform.position.x, 18f)) SpartaSound.Play(Sfx.PassVent, Sfx.FxThaw, 0.5f);   // a new cycle: the bubbling + hiss clip
            lastT = t;
            if (steam != null)
            {
                bool on = t >= 1f && t < 2.15f;
                if (steam.enabled != on) steam.enabled = on;
                if (on)
                {
                    float k = t < 1.15f ? (t - 1f) / 0.15f : (t > 2f ? 1f - (t - 2f) / 0.15f : 1f);
                    steam.widthMultiplier = Width * (0.6f + 0.4f * k);
                    var c = new Color(1f, 0.88f, 0.7f, 0.4f * k);   // (soft: a white HDR column drowned the screen in bloom)
                    steam.sharedMaterial = NeonDraw.GetMaterial(NeonDraw.Hdr(c, 0.75f, 0.4f * k));
                    steam.SetPosition(1, new Vector3(0f, Height * k, 0f));
                }
            }
            // the tell: yellow bubbling 1 s before (the mouth glows), little bubbles popping
            if (mouth != null) mouth.sharedMaterial = NeonDraw.GetMaterial(NeonDraw.Hdr(SpartaLook.Tell, t < 1f ? 2.4f : 0.9f));
            if (t < 1f && Time.time >= nextBubble)
            {
                nextBubble = Time.time + 0.18f;
                Particles.Burst(transform.position + new Vector3(Random.Range(-0.4f, 0.4f), 0.15f, 0f), SpartaLook.Tell, 3, 1.2f, 0.12f, 0.35f, Particles.Tex.Spark);
            }
        }
    }
}
