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
        /// <summary>DARK MAGE CASTLE 2.5 km: its obstacles forgive a slightly-off jump more often than NEON GAUNTLET's
        /// gaps and platforms, so bots slip up more there (tuned by simulation to the same distances: 14 bots,
        /// Normal mean ~700-800 m, Easy winner ~620-650 m). Retuned 2026-11-04 for the castle with everything the practice
        /// castle had and one chandelier for everyone: Normal 2.5 -> 858 m, 3.5 -> 684 m, 4.0 -> 689 m (below ~3.5 the
        /// deaths even a perfect bot can't avoid set the limit); Easy run winners 3.5 -> 729 m, 5 -> 568 m. 2026-11-05 (left
        /// swings capped at 30 deg, faster floor chases, one fireball): Normal 3.0 -> 750 m; Easy 3.8 -> 700 m, 4.3 -> 555 m.
        /// Then floor chases after 10 s on any floor, whatever is ahead: Normal 3.0 -> 854 m, 3.6 -> 774 m; Easy 4.6 -> 632 m.</summary>
        public static float CastleFactor = 5f, CastleEasyFactor = 6.1f;   // 2026-11-06 (denser floors, bots escape chases): Normal 3.6 -> 1056 m, 5 -> 779, 6 -> 619; Easy run winners 4.6 -> 861, 5.7 -> 736, 6.5 -> 499
        /// <summary>SPARTA 2.5 km: the same idea (BotSim-tuned to the castle's targets once it goes online).</summary>
        public static float SpartaFactor = 5f, SpartaEasyFactor = 6.1f;
        /// <summary>SPARTA: how often a bot times a PHALANX PUSH over a wide gap (docs/design/SPARTA_MAP_SPEC.md 8).</summary>
        float PushSkill { get { return perfect ? 1f : difficulty == BotDifficulty.Easy ? 0f : difficulty == BotDifficulty.Normal ? 0.6f : 0.95f; } }
        readonly System.Collections.Generic.Dictionary<LevelGenerator.BotHint, bool> pushRoll = new System.Collections.Generic.Dictionary<LevelGenerator.BotHint, bool>();

        public RunnerController runner;
        Rigidbody2D runnerBody;
        public LevelGenerator level;
        public BotDifficulty difficulty = BotDifficulty.Normal;
        /// <summary>1 = average for the level. Lower = better (fewer mistakes). Fixed for a whole match.</summary>
        public float talent = 1f;
        /// <summary>How often this bot goes for a mystery box (it never knows what's inside; it's a risky jump).</summary>
        public float greed = 0.5f;
        /// <summary>For tests: no mistakes and no timing noise.</summary>
        public bool perfect { get { return perfectSet || anchor; } set { perfectSet = value; } }
        bool perfectSet;
        /// <summary>HARD bot match: one of the two bots that always make it to the finish this run (no mistakes).</summary>
        public bool anchor;
        /// <summary>For tests: always take this option of a castle choice (0 = choose as usual).</summary>
        public int forceOption;
        /// <summary>Debug: where the last press happened.</summary>
        public float LastPressX = -1f, LastPressHold, LastPlannedX;
        public readonly System.Collections.Generic.List<string> Trace = new System.Collections.Generic.List<string>();
        public static bool TraceOn;
        // call sites check TraceOn first, so the message isn't even built when tracing is off
        void T(string m) { if (!TraceOn) return; Trace.Add(m); if (Trace.Count > 24) Trace.RemoveAt(0); }

        struct Event
        {
            public float x; public float hold; public LevelGenerator.BotHint hint; public bool useDynamic; public bool air;
            public bool unlessBoosted;   // a box on the straight: skipped while we hold a boost worth keeping (see Boosted)
        }

        readonly List<Event> events = new List<Event>();
        readonly HashSet<LevelGenerator.BotHint> seen = new HashSet<LevelGenerator.BotHint>();
        readonly HashSet<int> soapSeen = new HashSet<int>();
        // DARK MAGE CASTLE: the option picked for each choice, the balls already hopped, the throw being timed
        readonly Dictionary<int, int> picks = new Dictionary<int, int>();
        readonly HashSet<int> ballSeen = new HashSet<int>();
        Chandelier hangPlan;
        CastleChase lastChase;
        float releaseAt = -1f;
        int scanned;
        float lastX = float.MinValue;
        bool wasFrozen;
        bool pressPending;
        float holdUntil = -1f;
        float bumpHandled = -10f;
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
            runnerBody = r != null ? r.GetComponent<Rigidbody2D>() : null;
            level = lv;
            difficulty = diff;
            talent = talentValue;
            rng = new System.Random(seed);
            // better bots are more careful with mystery boxes
            greed = diff == BotDifficulty.Easy ? Mathf.Lerp(0.25f, 0.6f, Rand())
                  : diff == BotDifficulty.Normal ? Mathf.Lerp(0.04f, 0.18f, Rand())
                  : Mathf.Lerp(0.02f, 0.1f, Rand());
            // GALAXY RUN: how well this bot reads lanes - some are sharper, some sloppier (spreads the run times)
            galaxySkill = Mathf.Lerp(0.75f, 1.3f, Rand());
            r.input = this;
            r.isLocalPlayer = false;
        }

        /// <summary>Call when a new run (new track) starts.</summary>
        public void ResetForRun()
        {
            boostAim = -1f;
            laneBox = null; WantedLane = -1;
            galaxyStart = -1f; galaxyFloor = -1f;
            dodgeRolledUntilX = dodgeSkipUntilX = float.MinValue;
            events.Clear();
            seen.Clear();
            soapSeen.Clear();
            picks.Clear();
            ballSeen.Clear();
            hangPlan = null;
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
            float castle = difficulty == BotDifficulty.Easy ? CastleEasyFactor : CastleFactor;
            float sparta = difficulty == BotDifficulty.Easy ? SpartaEasyFactor : SpartaFactor;
            bool straight = level.OnStraight(level.DistanceOf(x));
            return MistakeOnTrack(x) * (level.IsCastle && !straight ? castle : level.IsSparta && !straight ? sparta : 1f);
        }

        float MistakeOnTrack(float x)
        {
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

        /// <summary>How often a bot reads a castle tell right (the torch door, the lottery mirror's colour, the lever).</summary>
        /// <summary>How often a chased bot takes the way off its floor (it's being chased: that's the whole point).</summary>
        float ChaseSkill { get { return perfect ? 1f : difficulty == BotDifficulty.Easy ? 0.75f : difficulty == BotDifficulty.Normal ? 0.95f : 1f; } }

        float ChoiceSkill { get { return perfect ? 1f : difficulty == BotDifficulty.Easy ? 0.6f : difficulty == BotDifficulty.Normal ? 0.85f : 0.95f; } }

        /// <summary>The option this bot takes in a castle choice (decided the first time it sees it).</summary>
        int Pick(int group)
        {
            int o;
            if (picks.TryGetValue(group, out o)) return o;
            LevelGenerator.Choice c;
            if (!level.Choices.TryGetValue(group, out c) || c.options < 1) return 0;
            if (forceOption > 0 && forceOption <= c.options) return picks[group] = forceOption;   // tests
            // chased: any way onto another floor gets you away (standing on another floor ends a chase) - the boulder
            // is always on the ground floor, so up; from the spirit down if there is a way down, else up
            var chase = CastleChase.After(runner);
            int escape = chase == null ? 0 : (chase.kind == CastleChase.Kind.Boulder ? c.upOption : (c.downOption > 0 ? c.downOption : c.upOption));
            if (escape > 0 && (perfect || Rand() < ChaseSkill)) { picks[group] = escape; return escape; }
            if (c.right > 0) o = Rand() < ChoiceSkill ? c.right : c.right % c.options + 1;   // read the tell, or the other way
            else o = 1 + rng.Next(c.options);   // equal paths: any
            // still chased by the boulder (already up a floor): not back down to it
            int back = chase == null || chase.kind != CastleChase.Kind.Boulder ? 0 : c.downOption;
            if (back > 0 && o == back && c.options > 1 && (perfect || Rand() < ChaseSkill)) o = o % c.options + 1;
            picks[group] = o;
            return o;
        }

        void Plan(LevelGenerator.BotHint h, float v)
        {
            if (h.group != 0 && h.option != Pick(h.group)) return;   // the other way of a castle choice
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
                    if (!perfect && Rand() < p * 0.8f) events.Add(new Event { x = Mathf.Lerp(h.x, h.x2, Rand()), hold = 0.42f, hint = h });
                    break;
                case LevelGenerator.HintKind.AvoidTap:
                    if (mistake) events.Add(new Event { x = h.x, hold = 0.05f, air = true, hint = h });
                    break;
            }
        }

        /// <summary>Holding an effect worth keeping on the straight: SPEED BOOST, or a LOSER BOOST still worth more
        /// than +40%. In its last 3 seconds a boost isn't worth keeping any more - a new box may give another.</summary>
        bool Boosted
        {
            get
            {
                if (level != null && level.IsMarathon) return false;   // marathon boxes never replace the boost: take them all
                if (runner.EffectSecondsLeft <= KeepBoostSeconds) return false;
                return runner.Effect == BoxEffect.SpeedBoost || (runner.Effect == BoxEffect.LoserBoost && runner.LoserBonusPercent > WeakLoserPercent);
            }
        }
        const float KeepBoostSeconds = 3f;

        /// <summary>MARATHON: how many seconds before the finish this bot means to fire its kept SPEED BOOST (-1 = not
        /// picked yet). Picked once a run, around 15 s but never spot on - people misjudge it at high speed (developer:
        /// no "tip top" 15 s); most fire too early, some a little late. Better bots are closer.</summary>
        float boostAim = -1f;

        /// <summary>GALAXY RUN: the lane this bot wants now (0 low, 1 high; -1 = no wish). Read by the runner each step.</summary>
        public int WantedLane = -1;
        MysteryBox laneBox;     // the next box the bot is thinking about
        float laneSeenAt = -1f; // when it came into view (the reaction runs from then)
        bool laneReads;         // this box: does the bot manage to read it at all (rolled once, worse the faster)
        /// <summary>This bot's lane-reading mistakes x this (0.75 sharp .. 1.3 sloppy).</summary>
        public float galaxySkill = 1f;

        /// <summary>GALAXY RUN bot run times are held to this window (developer 2026-12-01: "never under 2:58, up to
        /// 3:10"; then 2:40-2:50 - a bot must not post a time a person can't reach).</summary>
        public const float GalaxyFastest = 155f, GalaxySlowest = 165f;   // 2:35 .. 2:45 (developer 2026-12-02)
        float galaxyStart = -1f, galaxyFloor = -1f;

        /// <summary>Holds a GALAXY RUN bot's speed inside its time window: never so fast it would finish before its own
        /// fastest time (178-184 s, picked per run), and over the last 3 km never so slow it would finish after 190 s.
        /// Called by the runner with the speed it would have; returns the speed to use.</summary>
        /// <summary>GALAXY RUN: a bot gets this share of what a box gives a person (STAMINA and the SPEED BOOST step):
        /// tuned so bots fly ~2:58-3:10 on their own, the governor below only trims the odd one.</summary>
        public static float GalaxyBotGain = 1f;   // measured (10 runners, no governor): 1.0 -> 155-171 s, 0.7 -> 183-205 s; window 155-165 s: 1.0 + governor -> 156.2-163.6 s

        /// <summary>Seconds this bot would need for the `left` metres at speed `v`: a running boost only lasts its
        /// seconds, a kept one will be fired (15 s at its factor), the rest goes at the plain speed (more STAMINA to
        /// come is not counted, so it errs slow - fine: it's exact near the line, where it matters).</summary>
        float GalaxyProjected(float v, float left)
        {
            if (runner.MarathonBoosting)
            {
                float bf = Mathf.Max(1f, runner.CurrentBoostFactor), tb = runner.EffectSecondsLeft;
                return left <= v * tb ? left / v : tb + (left - v * tb) / (v / bf);
            }
            if (runner.KeptBoosts > 0 && !runner.BoostFired)
            {
                float kb = runner.KeptBoostFactor, d = Mathf.Min(left, v * kb * BoxEffects.MarathonBoostSeconds);
                return d / (v * kb) + (left - d) / v;
            }
            return left / v;
        }

        /// <summary>Test switch: bots fly free (to measure their natural times).</summary>
        public static bool GalaxyGovernOff;

        public float GalaxyGovern(float v)
        {
            if (GalaxyGovernOff || runner == null || level == null || !runner.IsRunning) return v;
            if (galaxyStart < 0f)
            {
                galaxyStart = Time.time;
                galaxyFloor = GalaxyFastest + Rand() * 8f;   // each bot its own floor: the times spread over the window
            }
            float elapsed = Time.time - galaxyStart;
            float left = level.FinishDistance - runner.Distance;
            if (left <= 0f) return v;
            // (no cap at all once the bot's floor time has come: before that, a "metres left / time left" cap only
            // ever crept up to the line - the bots stood at 9999.99 m)
            if (v < 0.1f) return v;
            float proj = GalaxyProjected(v, left);
            if (elapsed < galaxyFloor - 0.05f)
            {
                // it would finish before its floor time: slow it just enough (only then - a flat "metres left / time
                // left" cap choked every boost mid-run and the bots all came in at the slowest time)
                float wanted = galaxyFloor - elapsed;
                if (proj < wanted) v *= Mathf.Max(0.05f, proj / wanted);
            }
            if (left < 5000f)
            {
                // over the second half: one that would come in after the slowest time is helped along a little
                float wanted = Mathf.Max(0.25f, GalaxySlowest - 1f - elapsed);
                if (proj > wanted) v *= Mathf.Min(3f, proj / wanted);   // (aims at the slowest time: never past its floor)
            }
            return v;
        }

        /// <summary>The chance a bot fails to read the next box's lane at this speed (developer 2026-12-01: hardly
        /// any mistakes at the start, more and more the faster it flies - nobody can react at a few hundred m/s).</summary>
        public static float GalaxyBaseMiss = 0.105f, GalaxyMissRamp = 80f;
        public static float GalaxyMissChance(float v)
        {
            // (tuned so bot runs last ~2:50-3:10, developer 2026-12-01: a few slips even slow, then quickly more)
            return Mathf.Clamp01(GalaxyBaseMiss + Mathf.Clamp01((v - LevelGenerator.MarathonPace) / GalaxyMissRamp) * 0.9f);
        }
        /// <summary>How much track ahead a player sees (the camera): at a few hundred m/s that's a blink.</summary>
        public const float GalaxyViewAhead = 16f;

        /// <summary>GALAXY RUN lanes, like a person: right after a box the bot guesses the next one's lane; a moment
        /// before it arrives the bot reads it - or, more often the faster it flies (GalaxyMissChance), fails to and
        /// keeps its guess. Slow = every box; at ~100 m/s about one in four is missed, flat out about one in two.</summary>
        void GalaxyLane(float v)
        {
            float x = runner.transform.position.x;
            MysteryBox next = null;
            var live = MysteryBox.Live;
            for (int i = 0; i < live.Count; i++)
            {
                var b = live[i];
                if (b == null || b.TakenBy(runner)) continue;
                float bx = b.transform.position.x;
                if (bx < x + 0.3f) continue;
                if (next == null || bx < next.transform.position.x) next = b;
            }
            if (next == null) return;
            float ground = level.baseGroundY;
            int need = next.transform.position.y - ground > 2f ? 1 : 0;
            if (next != laneBox)
            {
                // a new box ahead: a guess for now (stay where you are a bit more often than not)
                laneBox = next;
                laneSeenAt = -1f;
                if (!perfect) WantedLane = Rand() < 0.55f ? runner.Lane : 1 - runner.Lane;
            }
            float dx = next.transform.position.x - x;
            if (perfect) { WantedLane = need; return; }
            // it starts reading a box a little before it arrives (time, not metres: at any speed there's room to move);
            // whether it reads it right is the speed-based chance below - that is the only thing that gets harder
            if (dx > Mathf.Max(GalaxyViewAhead, v * 0.45f)) return;
            if (laneSeenAt < 0f)
            {
                laneSeenAt = Time.time;
                laneReads = Rand() >= GalaxyMissChance(v) * galaxySkill;   // too fast to make it out: it stays with its guess
            }
            if (!laneReads) return;
            WantedLane = need;
        }

        void MarathonBoost(float v)
        {
            if (!runner.CanFireBoost) return;
            if (boostAim < 0f)
            {
                float sigma = perfect ? 0f : difficulty == BotDifficulty.Easy ? 6f : difficulty == BotDifficulty.Normal ? 4f : 2.5f;
                float early = perfect ? 0f : difficulty == BotDifficulty.Easy ? 4f : difficulty == BotDifficulty.Normal ? 2.5f : 1.2f;
                boostAim = Mathf.Max(4f, BoxEffects.MarathonBoostSeconds + early + Gauss() * sigma);
            }
            float left = level.FinishDistance - runner.Distance;
            if (left <= v * (RunnerController.BoostArmSeconds + runner.KeptBoostFactor * boostAim)) runner.FireBoost();   // (it lies down a second first)
        }
        const int WeakLoserPercent = 40;

        /// <summary>How often a bot sees pink soap in time and hops over it.</summary>
        float SoapAvoid { get { return difficulty == BotDifficulty.Easy ? 0.5f : difficulty == BotDifficulty.Normal ? 0.8f : 0.95f; } }

        /// <summary>
        /// On a chandelier: works out (once) the moments of the swing whose throw lands on the target - the same
        /// swing and throw maths as the runner - and lets go in the middle of the first such window, with human
        /// timing noise; a mistake is letting go late, early or not at all (the drop).
        /// </summary>
        void ThinkHanging()
        {
            var ch = runner.Hanging;
            if (hangPlan != ch)
            {
                hangPlan = ch;
                releaseAt = -1f;
                var s = runner.Hang;
                float dt = Time.fixedDeltaTime, v = runner.CurrentSpeed;
                int first = -1, last = -1;
                for (int k = 0; k < 1000 && !s.done; k++)
                {
                    bool ok = ch.CanLetGo(s) && ch.ThrowDir(s) != 0 && ch.ThrowLands(ch.CenterAt(s.theta), ch.ThrowVx(s, v), ch.Kick(s.pumped, runner.jumpVelocity), runner.GravityUp, runner.GravityDown);
                    if (ok && first < 0) first = k;
                    if (ok) last = k;
                    if (!ok && first >= 0) break;
                    Chandelier.Step(ref s, ch.pump, runner.GravityUp, dt);
                }
                if (first >= 0)
                {
                    // the middle of the first window - but never later than its end (the swing may stop there)
                    float t = Mathf.Min((first + last) * 0.5f, first + 20) * dt;
                    if (!perfect)
                    {
                        float p = MistakeChance(runner.transform.position.x);
                        if (Rand() < p) t = Rand() < 0.5f ? 99f : t + (Rand() < 0.5f ? -1f : 1f) * Mathf.Lerp(0.15f, 0.35f, Rand());
                        else t += Mathf.Clamp(Gauss() * TimingSigma * 1.5f, -3f * TimingSigma, 3f * TimingSigma);
                    }
                    releaseAt = Time.time + Mathf.Max(0f, t);
                }
                if (TraceOn) T("hang window " + first + ".." + last + " release in " + (releaseAt - Time.time).ToString("0.00"));
            }
            if (releaseAt >= 0f && Time.time >= releaseAt)
            {
                releaseAt = -1f;
                pressPending = true;
                holdUntil = Time.time + 0.05f;
                if (TraceOn) T("let go@" + runner.transform.position.x.ToString("0.0"));
            }
        }

        float dodgeSkipUntilX = float.MinValue;
        float dodgeRolledUntilX = float.MinValue;   // the hazard ahead was already rolled for (seen / missed)

        /// <summary>
        /// The moving castle hazards follow RunClock, so where they'll be is known: if running on would get us hit within
        /// the next second, jump now with the first hold that stays clear (none clear: keep running and look again next
        /// step). A mistake is not seeing it. True when it pressed.
        /// </summary>
        bool DodgeTimed(float x, float v)
        {
            float feet = runner.transform.position.y - 0.92f;
            bool near = false;
            foreach (var h in TimedHazards.All)
                if (h != null && h.ToX > x && h.FromX < x + v * 1.1f + 1f && Mathf.Abs(h.FloorY - feet) < 0.6f) { near = true; break; }
            if (!near || !PathHit(x, feet, v, -1f, DodgePad)) return false;
            if (x < dodgeSkipUntilX) return false;
            // one roll per hazard, not per physics step: while it waits for a jump that clears, a bot used to roll
            // "didn't see it" every step, so a single hazard cost it dozens of mistake chances
            if (x >= dodgeRolledUntilX)
            {
                dodgeRolledUntilX = x + v * 0.6f;
                if (!perfect && Rand() < MistakeChance(x)) { dodgeSkipUntilX = dodgeRolledUntilX; return false; }
            }
            // the next planned jump: a dodge that flies over its take-off spot would miss it (a pit or crumbling floor
            // right after the hazard), so those holds are the last resort
            float nextPlan = float.MaxValue;
            foreach (var e in events) if (!e.air && e.x > x + 0.3f) nextPlan = Mathf.Min(nextPlan, e.x);
            for (int pass = 0; pass < 3; pass++)
                foreach (float hold in DodgeHolds)
                {
                    // nothing clears with the margin: running on without it beats jumping into a swing
                    if (pass == 2 && hold == DodgeHolds[0] && !PathHit(x, feet, v, -1f)) return false;
                    if (pass == 0 && x + LandDx(hold, v) > nextPlan - 0.3f) continue;
                    if (PathHit(x, feet, v, hold, pass < 2 ? DodgePad : 0f)) continue;
                    pressPending = true;
                    holdUntil = Time.time + hold;
                    if (TraceOn) T("dodge@" + x.ToString("0.0") + " hold " + hold.ToString("0.00") + " pass " + pass);
                    return true;
                }
            if (TraceOn && Time.frameCount % 5 == 0) T("noclear@" + x.ToString("0.0"));
            return false;
        }
        static readonly float[] DodgeHolds = { 0.42f, 0.25f, 0.12f, 0.02f };
        /// <summary>How much bigger than our body the look-ahead keeps clear (small timing differences).</summary>
        const float DodgePad = 0.15f;

        /// <summary>How far a jump with this hold goes before it is back on a flat floor.</summary>
        float LandDx(float hold, float v)
        {
            for (float dx = 0.5f; dx < 40f; dx += 0.25f)
                if (level.FeetAt(hold, v, dx) < 0f) return dx;
            return 40f;
        }

        /// <summary>Would we be hit in the next second running on (hold &lt; 0) or jumping now with this hold?
        /// (flat floor assumed: the moving hazards stand on plain floor; pad = margin round the body)</summary>
        bool PathHit(float x, float feet, float v, float hold, float pad = 0f)
        {
            float now = RunClock.Now, end = 1.1f;
            for (float t = 0.02f; t <= end; t += 0.02f)
            {
                float dx = v * t, h = hold < 0f ? 0f : level.FeetAt(hold, v, dx);
                // landed again: only a moment more counts (the next ball / stone gets a jump of its own)
                if (h < 0f) { h = 0f; end = Mathf.Min(end, t + 0.3f); }
                var body = new Rect(x + dx - 0.3f - pad, feet + h - pad, 0.6f + pad * 2f, 1.8f + pad * 2f);
                foreach (var hz in TimedHazards.All)
                    if (hz != null && hz.ToX > body.xMin && hz.FromX < body.xMax && hz.Hits(body, now + t)) return true;
            }
            return false;
        }

        static readonly float[] AimHolds = { 0.42f, 0.34f, 0.26f, 0.18f, 0.1f, 0.02f };

        /// <summary>
        /// The castle's chandeliers are one for everyone: one somebody left swinging hangs elsewhere than where the
        /// track planned this jump. If the planned jump (taking off at x now) would catch the ring hanging still, find a
        /// hold that catches it where it will really be. 0 = no swinging chandelier involved, 1 = found (`hold`),
        /// -1 = none catches it from here.
        /// </summary>
        int AimAtSwingingRing(float x, float v, float planned, out float hold)
        {
            hold = planned;
            if (Chandelier.All.Count == 0) return 0;
            float feet = runner.transform.position.y - 0.92f;
            foreach (var ch in Chandelier.All)
            {
                if (ch == null || ch.UsedBy(runner)) continue;
                Vector2 rest = ch.Ring;
                if (rest.x < x || rest.x > x + v * 1.3f + 2f) continue;
                if (TraceOn && Mathf.Abs(rest.y - (feet + 4f)) < 3f)
                    T("ring@" + rest.x.ToString("0.0") + (ch.Disturbed ? " swinging th=" + ch.theta.ToString("0.00") : " still") + " plannedCatchesAtRest=" + JumpCatches(ch, x, feet, v, planned, true));
                if (!ch.Disturbed) continue;
                if (!JumpCatches(ch, x, feet, v, planned, true)) continue;   // not a jump at this chandelier
                if (JumpCatches(ch, x, feet, v, planned, false)) return 0;   // the planned one still catches it
                foreach (float h in AimHolds)
                    if (JumpCatches(ch, x, feet, v, h, false)) { hold = h; return 1; }
                return -1;
            }
            return 0;
        }

        /// <summary>Does a jump from x now (hold h) fly into the ring - hanging still (`atRest`) or swinging as it will?</summary>
        bool JumpCatches(Chandelier ch, float x, float feet, float v, float h, bool atRest)
        {
            for (float t = 0.04f; t < 1.3f; t += 0.02f)
            {
                float dy = level.FeetAt(h, v, v * t);
                if (dy < -1f) return false;   // landed again
                var c = new Vector2(x + v * t, feet + dy + 0.92f);
                if (ch.Catches(c, atRest ? ch.Ring : ch.RingAfter(t))) return true;
            }
            return false;
        }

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
            if (level.IsMarathon) { MarathonBoost(v); GalaxyLane(v); return; }   // GALAXY RUN: no jumps, only lanes

            // a castle chase just started after us: read the stretch ahead again, now looking for the way out
            var chasing = CastleChase.All.Count > 0 ? CastleChase.After(runner) : null;
            if (chasing != lastChase)
            {
                lastChase = chasing;
                if (chasing != null) { events.Clear(); seen.Clear(); picks.Clear(); scanned = 0; }
            }

            // swinging on a castle chandelier: time the throw (the swing goes back and forth, so no "sent back" here)
            if (runner.Hanging != null) { ThinkHanging(); return; }
            hangPlan = null;

            // sent back (second life): read the stretch ahead again from scratch
            if (x < lastX - 2f) { events.Clear(); seen.Clear(); scanned = 0; pressPending = false; holdUntil = -1f; dodgeRolledUntilX = dodgeSkipUntilX = float.MinValue; }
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

            // SPARTA: bumped a phalanx front / wicker wall - jump it as soon as we can run again
            if (runner.BumpedAt > bumpHandled && !runner.IsStunned && runner.CanJumpNow)
            {
                bumpHandled = runner.BumpedAt;
                pressPending = true;
                holdUntil = Time.time + 0.42f;
                return;
            }

            // castle axes, rhythmic spikes, falling stones: look ahead, and jump (or not) so none of them hits us
            if (TimedHazards.All.Count > 0 && runner.CanJumpNow && DodgeTimed(x, v)) return;
            if (TraceOn && events.Count > 0 && Time.frameCount % 20 == 0) T("at " + x.ToString("0.0") + " y=" + runner.transform.position.y.ToString("0.0") + " next " + events[0].x.ToString("0.0") + " can=" + runner.CanJumpNow + " st=" + runner.Stun);

            // castle barrels / cannonballs rolling at us on our floor: hop each one as it comes
            if (CastleBarrel.All.Count > 0 && runner.CanJumpNow)
            {
                float feet = runner.transform.position.y - 0.92f;
                foreach (var b in CastleBarrel.All)
                {
                    if (b == null || !b.ArmedFor(runner) || Mathf.Abs(b.floorY - feet) > 0.6f || b.lift > 1.5f || b.bounce > 0f) continue;   // (a high fireball: stay low; bouncing balls: the look-ahead)
                    float dx = b.X - x;
                    if (dx < 0.4f || dx > (v + b.speed) * 0.27f || !ballSeen.Add(b.BallId)) continue;
                    if (!perfect && Rand() < MistakeChance(x)) continue;   // didn't see it coming
                    pressPending = true;
                    holdUntil = Time.time + 0.15f;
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
                float y = runner.transform.position.y;
                // below its floor and coming down: we'll never land there, so don't wait for it
                bool otherFloor = e.hint != null && !e.hint.InBand(y) && y < e.hint.bandHi && runnerBody != null && runnerBody.linearVelocity.y <= 0f;
                if (!e.air && !runner.CanJumpNow && !otherFloor)
                {
                    if (x <= e.x + Mathf.Max(0.6f, v * 0.35f)) { if (TraceOn) T("wait@" + x.ToString("0.0") + " for " + e.x.ToString("0.0") + " y=" + runner.transform.position.y.ToString("0.00") + " g=" + runner.IsGrounded); return; }
                    if (TraceOn) T("late press@" + x.ToString("0.0") + " for " + e.x.ToString("0.0"));
                }
                events.RemoveAt(next);
                if (e.unlessBoosted && Boosted) return;   // keep the boost: run under this box
                // a box isn't worth jumping into a crusher / an axe for
                if (e.hint != null && e.hint.optional && TimedHazards.All.Count > 0 && PathHit(x, runner.transform.position.y - 0.92f, v, e.hold)) return;
                if (e.hint != null && !e.hint.InBand(runner.transform.position.y))
                {
                    // still coming down from above onto that floor (a big throw): keep it for when we land
                    if (!runner.CanJumpNow && runner.transform.position.y >= e.hint.bandHi && x <= e.x + Mathf.Max(1f, v * 0.5f)) { events.Add(e); return; }
                    if (TraceOn) T("skip@" + x.ToString("0.0") + " band " + e.hint.bandLo.ToString("0") + ".." + e.hint.bandHi.ToString("0"));
                    return;   // a castle floor we're not on
                }
                // SPARTA: a wide phalanx gap - wait for the shields' rising half (a PHALANX PUSH), never past the edge
                if (e.hint != null && !float.IsNaN(e.hint.pushUntilX) && !PhalanxBlock.Rising && x < e.hint.pushUntilX)
                {
                    bool tries;
                    if (!pushRoll.TryGetValue(e.hint, out tries)) { tries = Rand() < PushSkill; pushRoll[e.hint] = tries; }
                    float toRise = SpartaLook.Step - Mathf.Repeat(RunClock.Now, SpartaLook.Step);
                    if (!tries || x + v * toRise < e.hint.pushUntilX) { events.Add(e); return; }   // (no push: jump at the edge)
                }
                float hold = e.useDynamic ? e.hint.dynamicHold() : e.hold;
                // a jump at a chandelier somebody left swinging: aim at where its ring will be (or wait a moment)
                float aimHold = hold;
                int aim = e.air ? 0 : AimAtSwingingRing(x, v, hold, out aimHold);
                if (aim < 0 && x < e.x + v * 0.3f) { events.Add(e); return; }   // no jump catches it yet: a step later may
                if (aim > 0) hold = aimHold;
                pressPending = true;
                holdUntil = Time.time + hold;
                LastPressX = x; LastPressHold = hold; LastPlannedX = e.x;
                if (TraceOn) T("press@" + x.ToString("0.0") + " plan " + e.x.ToString("0.0") + " hold " + hold.ToString("0.00") + " grounded=" + runner.IsGrounded);
            }
        }
    }
}
