using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    public enum BotDifficulty { Easy, Normal, Hard }

    /// <summary>
    /// Plays a runner like a person would: reads what's coming (the level's bot hints),
    /// presses the button with human-like timing noise, and sometimes makes a mistake.
    /// How often depends on the difficulty, the bot's own talent and how hard the track is there.
    /// </summary>
    public class BotBrain : MonoBehaviour, IRunnerInput
    {
        // chance of a mistake per obstacle, before talent and track difficulty (tuned by simulation)
        public static float EasyRampMeters = 200f, EasyRampMax = 5f;   // Easy: shakier with distance (sim: 14 bots, winner ~620 m)
        // calibrated with the helpful mystery boxes on the track (second life / safety net keep bots going longer)
        // sim, 14 bots: Normal mean ~800 m, Easy winner ~650 m
        public static float EasyRate = 0.033f, NormalRate = 0.0145f, HardRate = 0.0105f;

        public RunnerController runner;
        public LevelGenerator level;
        public BotDifficulty difficulty = BotDifficulty.Normal;
        /// <summary>1 = average for the level. Lower = better (fewer mistakes). Fixed for a whole match.</summary>
        public float talent = 1f;
        /// <summary>How often this bot goes for a mystery box (it never knows what's inside; it's a risky jump).</summary>
        public float greed = 0.5f;
        /// <summary>For tests: no mistakes and no timing noise.</summary>
        public bool perfect;
        /// <summary>Debug: where the last press happened.</summary>
        public float LastPressX = -1f, LastPressHold, LastPlannedX;
        public readonly System.Collections.Generic.List<string> Trace = new System.Collections.Generic.List<string>();
        public static bool TraceOn;
        // call sites check TraceOn first, so the message isn't even built when tracing is off
        void T(string m) { if (!TraceOn) return; Trace.Add(m); if (Trace.Count > 12) Trace.RemoveAt(0); }

        struct Event
        {
            public float x; public float hold; public LevelGenerator.BotHint hint; public bool useDynamic; public bool air;
            public bool unlessBoosted;   // a box on the straight: skipped while we hold a boost worth keeping (see Boosted)
        }

        readonly List<Event> events = new List<Event>();
        readonly HashSet<LevelGenerator.BotHint> seen = new HashSet<LevelGenerator.BotHint>();
        readonly HashSet<int> soapSeen = new HashSet<int>();
        int scanned;
        float lastX = float.MinValue;
        bool wasFrozen;
        bool pressPending;
        float holdUntil = -1f;
        System.Random rng;

        public float Rate
        {
            get { return difficulty == BotDifficulty.Easy ? EasyRate : difficulty == BotDifficulty.Normal ? NormalRate : HardRate; }
        }
        float TimingSigma { get { return difficulty == BotDifficulty.Easy ? 0.035f : difficulty == BotDifficulty.Normal ? 0.022f : 0.012f; } }
        float HoldSigma { get { return difficulty == BotDifficulty.Easy ? 0.03f : difficulty == BotDifficulty.Normal ? 0.02f : 0.01f; } }

        public void Setup(RunnerController r, LevelGenerator lv, BotDifficulty diff, float talentValue, int seed)
        {
            runner = r;
            level = lv;
            difficulty = diff;
            talent = talentValue;
            rng = new System.Random(seed);
            // better bots are more careful with mystery boxes
            greed = diff == BotDifficulty.Easy ? Mathf.Lerp(0.25f, 0.6f, Rand())
                  : diff == BotDifficulty.Normal ? Mathf.Lerp(0.04f, 0.18f, Rand())
                  : Mathf.Lerp(0.02f, 0.1f, Rand());
            r.input = this;
            r.isLocalPlayer = false;
        }

        /// <summary>Call when a new run (new track) starts.</summary>
        public void ResetForRun()
        {
            events.Clear();
            seen.Clear();
            soapSeen.Clear();
            scanned = 0;
            lastX = float.MinValue;
            pressPending = false;
            holdUntil = -1f;
        }

        public bool PressedThisFrame()
        {
            if (!pressPending) return false;
            pressPending = false;
            return true;
        }

        public bool IsHeld() { return Time.time < holdUntil; }

        float Rand() { return (float)rng.NextDouble(); }
        /// <summary>For tests: perfect bots ignore boxes (so the track itself is what's tested).</summary>
        public bool perfectSkipsBoxes;
        /// <summary>Fog (box): can't see far -> three times as many mistakes.</summary>
        float FogFactor { get { return runner != null && runner.Effect == BoxEffect.Fog ? 3f : 1f; } }
        float Gauss()
        {
            float u1 = Mathf.Max(1e-6f, Rand()), u2 = Rand();
            return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(2f * Mathf.PI * u2);
        }

        float MistakeChance(float x)
        {
            if (perfect) return 0f;
            float dist = level.DistanceOf(x);
            if (difficulty == BotDifficulty.Easy)
            {
                // Easy bots keep getting shakier the further they go, so even the best one rarely
                // gets far: a decent run beats them.
                float ramp = Mathf.Clamp(dist / EasyRampMeters, 0f, EasyRampMax);
                return Rate * talent * (0.3f + 1.4f * ramp) * FogFactor;
            }
            float d = level.DifficultyAt(dist);
            return Rate * talent * (0.2f + 1.4f * d) * FogFactor;   // few mistakes early on, more as the track gets hard
        }

        void Plan(LevelGenerator.BotHint h, float v)
        {
            float p = MistakeChance(h.x);
            bool mistake = Rand() < p;
            switch (h.kind)
            {
                case LevelGenerator.HintKind.Press:
                {
                    if (h.optional)
                    {
                        // On the flat straight boxes are the whole race: the only thing that wins it is SPEED
                        // BOOST. Grab every box until we have it (decided when we get there - the box we're
                        // about to open may be the one), then run underneath the rest, which would replace it.
                        if (h.box != null && !perfectSkipsBoxes && level.OnStraight(level.DistanceOf(h.x)))
                        {
                            float sx = perfect ? 0f : Mathf.Clamp(Gauss() * TimingSigma, -2.5f * TimingSigma, 2.5f * TimingSigma) * v;
                            events.Add(new Event { x = h.boxX + sx, hold = h.boxHold, hint = h, unlessBoosted = true });
                            return;
                        }
                        // a box floating over plain ground: hop for it, or just run underneath
                        if (h.box != null && !perfectSkipsBoxes && Rand() < greed)
                        {
                            float nx = perfect ? 0f : Mathf.Clamp(Gauss() * TimingSigma, -2.5f * TimingSigma, 2.5f * TimingSigma) * v;
                            events.Add(new Event { x = h.boxX + nx, hold = h.boxHold, hint = h });
                        }
                        return;
                    }
                    float x = h.x, hold = h.hold;
                    // a mystery box by this jump: go for it? (riskier jump, unknown prize)
                    if (h.box != null && !perfectSkipsBoxes && Rand() < greed) { x = h.boxX; hold = h.boxHold; }
                    if (mistake && h.lowHop) hold = 0.42f;                          // held too long
                    else if (mistake)
                    {
                        float m = Rand();
                        if (m < 0.45f) return;                                       // missed it completely
                        float off = Mathf.Lerp(0.12f, 0.28f, Rand());
                        x += (m < 0.75f ? off : -off) * v;                           // too late / too early
                    }
                    else if (!perfect)
                    {
                        x += Mathf.Clamp(Gauss() * TimingSigma, -2.5f * TimingSigma, 2.5f * TimingSigma) * v;
                        hold = Mathf.Max(0f, hold + Mathf.Clamp(Gauss() * HoldSigma, -2f * HoldSigma, 2f * HoldSigma));
                    }
                    events.Add(new Event { x = x, hold = hold, hint = h, useDynamic = !mistake && h.dynamicHold != null, air = h.inAir });
                    break;
                }
                case LevelGenerator.HintKind.Avoid:
                    if (!perfect && Rand() < p * 0.8f) events.Add(new Event { x = Mathf.Lerp(h.x, h.x2, Rand()), hold = 0.42f });
                    break;
                case LevelGenerator.HintKind.AvoidTap:
                    if (mistake) events.Add(new Event { x = h.x, hold = 0.05f, air = true });
                    break;
            }
        }

        /// <summary>Holding an effect worth keeping on the straight: SPEED BOOST, or a LOSER BOOST still worth more
        /// than +40%. In its last 3 seconds a boost isn't worth keeping any more - a new box may give another.</summary>
        bool Boosted
        {
            get
            {
                if (runner.EffectSecondsLeft <= KeepBoostSeconds) return false;
                return runner.Effect == BoxEffect.SpeedBoost || (runner.Effect == BoxEffect.LoserBoost && runner.LoserBonusPercent > WeakLoserPercent);
            }
        }
        const float KeepBoostSeconds = 3f;
        const int WeakLoserPercent = 40;

        /// <summary>How often a bot sees pink soap in time and hops over it.</summary>
        float SoapAvoid { get { return difficulty == BotDifficulty.Easy ? 0.5f : difficulty == BotDifficulty.Normal ? 0.8f : 0.95f; } }

        /// <summary>Called by the runner every physics step.</summary>
        public void Think()
        {
            if (runner == null || level == null || !runner.IsRunning || runner.IsDead) return;
            // frozen in ice: wait; when it breaks, forget the presses we were about to make (they're behind us now)
            if (runner.IsFrozen) { wasFrozen = true; pressPending = false; holdUntil = -1f; return; }
            float x = runner.transform.position.x;
            if (wasFrozen)
            {
                wasFrozen = false;
                for (int k = events.Count - 1; k >= 0; k--) if (events[k].x < x + 0.3f) events.RemoveAt(k);
            }
            float v = Mathf.Max(1f, runner.CurrentSpeed);

            // sent back (second life): read the stretch ahead again from scratch
            if (x < lastX - 2f) { events.Clear(); seen.Clear(); scanned = 0; pressPending = false; holdUntil = -1f; }
            lastX = x;

            // read what's coming up (~40 m ahead)
            var hints = level.Hints;
            int i = Mathf.Max(0, scanned - 8);
            for (; i < hints.Count; i++)
            {
                var h = hints[i];
                if (h.x > x + 40f) break;
                if (seen.Contains(h)) continue;
                seen.Add(h);
                if (h.x2 < x - 1f) continue;   // already behind us
                Plan(h, v);
                if (TraceOn) T("plan " + h.kind + "@" + h.x.ToString("0.0") + " events=" + events.Count);
            }
            scanned = i;

            // pink soap ahead: hop over it (most of the time - like a person, a bot sometimes doesn't see it)
            float hopAt = 0.3f + v * 0.13f;
            foreach (var s in Soap.All)
            {
                if (s == null || s.Used || !s.Landed || s.Owner == runner) continue;   // our own soap can't hurt us
                float dx = s.X - x;
                if (dx < 0.3f || dx > hopAt || !soapSeen.Add(s.Id)) continue;
                if (runner.CanJumpNow && (perfect || Rand() < SoapAvoid))
                {
                    pressPending = true;
                    holdUntil = Time.time + 0.05f;   // a short hop clears it
                    return;
                }
            }

            // jumped far ahead (teleport): forget what we planned for the stretch we skipped
            float stale = Mathf.Max(6f, v * 0.6f);
            for (int k = events.Count - 1; k >= 0; k--) if (x - events[k].x > stale) events.RemoveAt(k);

            // press when we get there
            int next = -1;
            for (int k = 0; k < events.Count; k++) if (next < 0 || events[k].x < events[next].x) next = k;
            if (next >= 0 && x >= events[next].x)
            {
                var e = events[next];
                // still in the air (just landing from the previous jump)? press the moment we touch down
                if (!e.air && !runner.CanJumpNow)
                {
                    if (x <= e.x + Mathf.Max(0.6f, v * 0.35f)) { if (TraceOn) T("wait@" + x.ToString("0.0") + " for " + e.x.ToString("0.0") + " y=" + runner.transform.position.y.ToString("0.00") + " g=" + runner.IsGrounded); return; }
                    if (TraceOn) T("late press@" + x.ToString("0.0") + " for " + e.x.ToString("0.0"));
                }
                events.RemoveAt(next);
                if (e.unlessBoosted && Boosted) return;   // keep the boost: run under this box
                float hold = e.useDynamic ? e.hint.dynamicHold() : e.hold;
                pressPending = true;
                holdUntil = Time.time + hold;
                LastPressX = x; LastPressHold = hold; LastPlannedX = e.x;
                if (TraceOn) T("press@" + x.ToString("0.0") + " plan " + e.x.ToString("0.0") + " hold " + hold.ToString("0.00") + " grounded=" + runner.IsGrounded);
            }
        }
    }
}
