using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>SPARTA phase 2 helpers: a sound only when the camera is near (a hazard far off the screen stays quiet).</summary>
    public static class SpartaSound
    {
        public static bool Near(float x, float range = 22f)
        {
            var cam = Camera.main;
            return cam != null && Mathf.Abs(cam.transform.position.x - x) < range;
        }

        /// <summary>Plays a SPARTA sound if its file exists, else the fallback.</summary>
        public static void Play(Sfx s, Sfx fallback, float volume = 1f, float pitch = 0f)
        {
            AudioManager.Play(AudioManager.Has(s) ? s : fallback, volume, pitch);
        }
    }

    /// <summary>
    /// ARROW VOLLEY over a phalanx gap (docs/design/SPARTA_MAP_SPEC.md 3.9): a Persian horn and a red shadow growing on the road for
    /// 1.5 s, then arrows rain 0.8 s. Only the ground is hit (feet below rim height): up on the shields, or flying over
    /// the gap, you're under the shield roof. Fall into the gap at the wrong moment and you're done. Global clock.
    /// </summary>
    public class ArrowVolley : MonoBehaviour, ITimedHazard
    {
        public const float Warn = 1.5f, Rain = 0.8f, Low = 1.2f;
        public float width = 4f, period = 5.2f, phase;
        Transform shadow, arrows;
        readonly List<LineRenderer> shafts = new List<LineRenderer>();
        float lastT = -1f;

        void Awake()
        {
            TimedHazards.All.Add(this);
            shadow = transform.Find("Shadow");
            arrows = transform.Find("Arrows");
            if (arrows != null) foreach (Transform a in arrows) shafts.Add(a.GetComponent<LineRenderer>());
            var hz = GetComponent<Hazard>();
            if (hz != null) hz.armedFor = r => Raining(RunClock.Now);
        }
        void OnDestroy() { TimedHazards.All.Remove(this); }

        float T(float clock) { return Mathf.Repeat(clock + phase * period, period); }
        public bool Raining(float clock) { float t = T(clock); return t >= Warn && t < Warn + Rain; }
        public float FromX { get { return transform.position.x; } }
        public float ToX { get { return transform.position.x + width; } }
        public float FloorY { get { return transform.position.y; } }

        public bool Hits(Rect body, float clock)
        {
            return Raining(clock) && body.xMax > FromX && body.xMin < ToX && body.yMin < FloorY + Low;
        }

        void Update()
        {
            float t = T(RunClock.Now);
            bool near = SpartaSound.Near(transform.position.x + width * 0.5f, 26f);
            if (near && lastT >= 0f)
            {
                if (t < lastT) SpartaSound.Play(Sfx.PassHorn, Sfx.SpFanfare, 0.5f, 0.7f);                  // a new cycle: the horn
                if (lastT < Warn && t >= Warn) SpartaSound.Play(Sfx.PassArrows, Sfx.SpArrows, 0.8f);         // the rain
            }
            lastT = t;
            // the tell: a red shadow on the road, growing over the 1.5 s
            if (shadow != null)
            {
                bool on = t < Warn + Rain;
                if (shadow.gameObject.activeSelf != on) shadow.gameObject.SetActive(on);
                if (on)
                {
                    float k = t < Warn ? t / Warn : 1f;
                    var sr = shadow.GetComponent<SpriteRenderer>();
                    if (sr != null) sr.color = new Color(SpartaLook.Hazard.r, SpartaLook.Hazard.g * 0.6f, SpartaLook.Hazard.b * 0.5f, 0.12f + 0.38f * k);
                    shadow.localScale = new Vector3(Mathf.Lerp(0.3f, 1f, k), 1f, 1f);
                }
            }
            // the arrows: falling streaks while it rains
            bool rain = t >= Warn && t < Warn + Rain;
            if (arrows != null && arrows.gameObject.activeSelf != rain) arrows.gameObject.SetActive(rain);
            if (!rain) return;
            float r = t - Warn;
            for (int i = 0; i < shafts.Count; i++)
            {
                var l = shafts[i];
                if (l == null) continue;
                float k = Mathf.Repeat(r / 0.28f + i * 0.37f, 1f);
                float x = width * ((i + 0.5f) / shafts.Count) + Mathf.Sin(i * 12.9f) * 0.3f;
                float y = Mathf.Lerp(9f, 0.1f, k);
                l.SetPosition(0, new Vector3(x + 0.35f, y + 0.9f, 0f));
                l.SetPosition(1, new Vector3(x, y, 0f));
            }
        }
    }

    /// <summary>
    /// IMMORTAL AMBUSH (3.10): a gold-masked Immortal rises from a ditch beside the road (0.8 s, the mask glints), swings
    /// his sword across the lane at 0.4-1.4 m (0.3 s) and sinks. Jump the swing. Global clock.
    /// </summary>
    public class ImmortalAmbush : MonoBehaviour, ITimedHazard
    {
        public const float Cycle = 3.2f, Rise = 0.8f, Swing = 0.3f, Sink = 0.4f, Reach = 1.5f;
        public float phase;
        Transform body, sword, glint;
        float lastT = -1f;

        void Awake()
        {
            TimedHazards.All.Add(this);
            body = transform.Find("Body");
            sword = transform.Find("Body/Sword");
            glint = transform.Find("Body/Glint");
            var hz = GetComponent<Hazard>();
            if (hz != null) hz.armedFor = r => Swinging(RunClock.Now);
        }
        void OnDestroy() { TimedHazards.All.Remove(this); }

        float T(float clock) { return Mathf.Repeat(clock + phase * Cycle, Cycle); }
        public bool Swinging(float clock) { float t = T(clock); return t >= Rise && t < Rise + Swing; }
        public float FromX { get { return transform.position.x - 0.3f; } }
        public float ToX { get { return transform.position.x + Reach; } }
        public float FloorY { get { return transform.position.y; } }

        public bool Hits(Rect b, float clock)
        {
            return Swinging(clock) && b.xMax > FromX && b.xMin < ToX && b.yMin < FloorY + 1.4f && b.yMax > FloorY + 0.4f;
        }

        void Update()
        {
            float t = T(RunClock.Now);
            if (lastT >= 0f && t < lastT && SpartaSound.Near(transform.position.x)) SpartaSound.Play(Sfx.PassImmortal, Sfx.SpScrape, 0.6f);
            lastT = t;
            if (body == null) return;
            // up out of the ditch, the swing, back down
            float up = t < Rise ? Mathf.SmoothStep(0f, 1f, t / Rise) : t < Rise + Swing ? 1f
                     : t < Rise + Swing + Sink ? 1f - Mathf.SmoothStep(0f, 1f, (t - Rise - Swing) / Sink) : 0f;
            body.localPosition = new Vector3(0f, Mathf.Lerp(-2.2f, 0f, up), 0f);
            body.gameObject.SetActive(up > 0.01f);
            if (glint != null) glint.gameObject.SetActive(t > Rise * 0.4f && t < Rise);
            if (sword != null)
            {
                float a = t < Rise ? 80f : t < Rise + Swing ? Mathf.Lerp(80f, -60f, (t - Rise) / Swing) : -60f;
                sword.localRotation = Quaternion.Euler(0f, 0f, a);
            }
        }
    }

    /// <summary>
    /// SEA SURGE (3.11): on a sea-side stretch a foam line forms (1.2 s), a wave rolls in over the road (1.2 s, up to
    /// 1.2 m), holds 0.6 s and recedes. Caught in it: stunned 1.5 s and washed back 2 m (not a crash). Jump the crest.
    /// </summary>
    public class SeaSurge : MonoBehaviour, ITimedHazard
    {
        public const float Foam = 1.2f, In = 1.2f, Hold = 0.6f, Out = 0.8f, Cycle = 5.6f, MaxH = 1.2f;
        public float width = 5f, phase;
        Transform water, foam;
        float lastT = -1f;

        void Awake()
        {
            TimedHazards.All.Add(this);
            water = transform.Find("Water");
            foam = transform.Find("Foam");
        }
        void OnDestroy() { TimedHazards.All.Remove(this); }

        float T(float clock) { return Mathf.Repeat(clock + phase * Cycle, Cycle); }
        /// <summary>The water's height over the road now (0 = dry).</summary>
        public float Height(float clock)
        {
            float t = T(clock) - Foam;
            if (t < 0f) return 0f;
            if (t < In) return MaxH * Mathf.SmoothStep(0f, 1f, t / In);
            if (t < In + Hold) return MaxH;
            if (t < In + Hold + Out) return MaxH * (1f - Mathf.SmoothStep(0f, 1f, (t - In - Hold) / Out));
            return 0f;
        }
        public float FromX { get { return transform.position.x; } }
        public float ToX { get { return transform.position.x + width; } }
        public float FloorY { get { return transform.position.y; } }

        public bool Hits(Rect b, float clock)
        {
            float h = Height(clock);
            return h > 0.15f && b.xMax > FromX && b.xMin < ToX && b.yMin < FloorY + h;
        }

        void OnTriggerStay2D(Collider2D other)
        {
            var r = other.GetComponent<RunnerController>();
            if (r == null || !r.IsRunning || r.IsDead || r.Collider == null) return;
            float h = Height(RunClock.Now);
            if (h > 0.15f && r.Collider.bounds.min.y < FloorY + h)
            {
                if (r.Knock(1.5f, 2f) && r.isLocalPlayer) Particles.Burst(r.transform.position, SpartaLook.SeaHigh, 18, 4f, 0.15f, 0.5f, Particles.Tex.Spark);
            }
        }

        void Update()
        {
            float t = T(RunClock.Now), h = Height(RunClock.Now);
            if (lastT >= 0f && lastT < Foam && t >= Foam && SpartaSound.Near(transform.position.x)) SpartaSound.Play(Sfx.PassWave, Sfx.SpWhoosh, 0.7f, 0.6f);
            lastT = t;
            if (water != null)
            {
                water.gameObject.SetActive(h > 0.02f);
                water.localScale = new Vector3(1f, Mathf.Max(0.01f, h), 1f);
            }
            // the tell: the foam line forming at the road's edge, then riding the crest
            if (foam != null)
            {
                bool on = t < Foam + In + Hold + Out;
                foam.gameObject.SetActive(on);
                foam.localPosition = new Vector3(0f, h + 0.02f, 0f);
                var lr = foam.GetComponent<LineRenderer>();
                if (lr != null) lr.widthMultiplier = t < Foam ? 0.03f + 0.07f * (t / Foam) : 0.1f;
            }
        }
    }

    /// <summary>
    /// ROLLING PERSIAN SHIELD (3.13): a spiked wicker shield (1.2 m) rolling against you at 4 m/s from `toX` down to
    /// `fromX`, again and again (global clock, the same for everyone). Jump over it.
    /// </summary>
    public class RollingShield : MonoBehaviour, ITimedHazard
    {
        public const float Speed = 4f, Radius = 0.6f, Rest = 0.8f;
        public float fromX, toX, roadY, phase;
        Rigidbody2D body;
        Collider2D col;
        Transform look;
        float nextRumble;

        void Awake()
        {
            TimedHazards.All.Add(this);
            body = GetComponent<Rigidbody2D>();
            col = GetComponent<Collider2D>();
            look = transform.Find("Look");
            var hz = GetComponent<Hazard>();
            if (hz != null) hz.armedFor = r => Visible(RunClock.Now);
        }
        void OnDestroy() { TimedHazards.All.Remove(this); }

        float Period { get { return (toX - fromX) / Speed + Rest; } }
        float T(float clock) { return Mathf.Repeat(clock + phase * Period, Period); }
        int CycleOf(float clock) { return Mathf.FloorToInt((clock + phase * Period) / Period); }
        // a shield never pops out right in front of a runner: a roll that would start with someone already within ~1 s
        // of its start doesn't come that time (decided once per roll; nothing passes through anyone)
        readonly Dictionary<int, bool> skipped = new Dictionary<int, bool>();
        RunnerController[] runners = new RunnerController[0];
        float nextLook, decidedPhase = -1f;
        public bool Visible(float clock)
        {
            if (T(clock) >= (toX - fromX) / Speed) return false;
            bool skip;
            return !(skipped.TryGetValue(CycleOf(clock), out skip) && skip);
        }

        void DecideRoll()
        {
            if (phase != decidedPhase) { skipped.Clear(); decidedPhase = phase; }   // (tests move the phase)
            int n = CycleOf(RunClock.Now);
            if (skipped.ContainsKey(n)) return;
            if (Time.time >= nextLook) { nextLook = Time.time + 0.5f; runners = Object.FindObjectsByType<RunnerController>(FindObjectsSortMode.None); }
            bool skip = false;
            foreach (var r in runners)
            {
                if (r == null || r.IsDead || !r.IsRunning) continue;
                Vector3 p = r.transform.position;
                float v = Mathf.Max(r.CurrentSpeed, 8f);
                if (p.y - 0.95f < roadY + 1.5f && p.x > toX - (v + Speed) * 1.0f && p.x < toX + 1f) { skip = true; break; }
            }
            skipped[n] = skip;
            if (skipped.Count > 8) skipped.Remove(n - 8);
        }
        public float XAt(float clock) { return toX - Speed * T(clock); }
        public float FromX { get { return fromX - Radius; } }
        public float ToX { get { return toX + Radius; } }
        public float FloorY { get { return roadY; } }

        public bool Hits(Rect b, float clock)
        {
            return Visible(clock) && TimedHazards.CircleHits(b, new Vector2(XAt(clock), roadY + Radius), Radius * 0.9f);
        }

        void FixedUpdate() { DecideRoll(); Place(); }
        void Update()
        {
            DecideRoll();
            Place();
            bool vis = Visible(RunClock.Now);
            if (look != null)
            {
                if (look.gameObject.activeSelf != vis) look.gameObject.SetActive(vis);
                look.localRotation = Quaternion.Euler(0f, 0f, RunClock.Now * Speed / Radius * Mathf.Rad2Deg);
            }
            if (vis && Time.time >= nextRumble && SpartaSound.Near(transform.position.x, 18f))
            {
                nextRumble = Time.time + 0.45f;
                SpartaSound.Play(Sfx.PassRumble, Sfx.SpScrape, 0.35f, 0.7f);
                Particles.Burst(new Vector3(transform.position.x + 0.5f, roadY + 0.1f, 0f), SpartaLook.RoadEdge, 3, 1.5f, 0.2f, 0.5f, Particles.Tex.Smoke);
            }
        }

        void Place()
        {
            bool vis = Visible(RunClock.Now);
            if (col != null && col.enabled != vis) col.enabled = vis;
            var p = new Vector2(vis ? XAt(RunClock.Now) : toX, roadY + Radius);
            if (body != null) body.MovePosition(p); else transform.position = p;
        }
    }

    /// <summary>
    /// "ASPIS": a hoplite at the end of a long phalanx chain holds out a spare shield. Grab it = +1 shield layer (capped
    /// as usual). Each runner takes it once; at most 2 on a track (LevelGenerator.Sparta.cs).
    /// </summary>
    public class AspisPickup : MonoBehaviour
    {
        readonly HashSet<RunnerController> taken = new HashSet<RunnerController>();
        Transform look;

        void Awake() { look = transform.Find("Look"); }

        void OnTriggerEnter2D(Collider2D other)
        {
            var r = other.GetComponent<RunnerController>();
            if (r == null || r.IsDead || !r.IsRunning || taken.Contains(r)) return;
            if (!r.AddShieldLayer()) return;
            taken.Add(r);
            if (r.isLocalPlayer)
            {
                Particles.Burst(transform.position, SpartaLook.Gold, 20, 4f, 0.2f, 0.5f, Particles.Tex.Star);
                if (look != null) look.gameObject.SetActive(false);
            }
        }

        void Update()
        {
            if (look == null || !look.gameObject.activeSelf) return;
            look.localPosition = new Vector3(0f, Mathf.Sin(Time.time * 3f) * 0.08f, 0f);
        }
    }

    /// <summary>The cliff overhang's rock (3.12): hitting it with your head = a short stun, then you drop straight down.</summary>
    public class Overhang : MonoBehaviour { }

    /// <summary>The finish: the phalanx roars and beats its shields as your runner crosses (your screen only).</summary>
    public class SpartaFinishRoar : MonoBehaviour
    {
        bool done;
        void Update()
        {
            var g = MJArena.Net.MultiplayerGame.Instance;
            if (g == null || g.runner == null) return;
            float x = g.runner.transform.position.x;
            if (x < transform.position.x - 5f) { done = false; return; }
            if (done || x < transform.position.x) return;
            done = true;
            SpartaSound.Play(Sfx.PassRoar, Sfx.SpSparta, 0.9f);
            Particles.Burst(transform.position + new Vector3(0f, 3f, 0f), SpartaLook.Ember, 40, 7f, 0.2f, 1f, Particles.Tex.Spark);
        }
    }
}
