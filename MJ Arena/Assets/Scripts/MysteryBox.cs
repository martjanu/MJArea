using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>What a mystery box gave you. Boxes give no points - only a (mostly helpful) effect.
    /// One effect at a time: a new box replaces the old one. (Changing this enum needs new builds.)</summary>
    public enum BoxEffect { None, Shield, DoubleJump, Fog, Teleport, SecondLife, SpeedBoost, Freeze, Lightning, LoserBoost, Soap, Stamina }

    /// <summary>Knocked out of running for a moment (sprint boxes): struck by lightning, slipped on soap,
    /// or slowed by a lightning strike nearby. Sent over the network so everyone sees it. Cursed / Surfed are
    /// slips on a unique set's soap (the DARK MAGE book turns you into a frog, the SPARTAN shield is surfed): the same 1 s, only the animation differs.</summary>
    public enum StunKind : byte { None, Zapped, Slipped, Jolted, Cursed, Surfed }

    public static class BoxEffects
    {
        /// <summary>The boxes on the full track.</summary>
        public static readonly BoxEffect[] All =
        {
            BoxEffect.Shield, BoxEffect.DoubleJump, BoxEffect.Fog, BoxEffect.Teleport, BoxEffect.SecondLife,
            BoxEffect.SpeedBoost, BoxEffect.Freeze
        };
        /// <summary>The boxes on a sprint (no obstacles, so FOG, SECOND LIFE and DOUBLE JUMP would do nothing):
        /// a pure race, decided by speed and by slowing the others down.</summary>
        public static readonly BoxEffect[] Sprint =
        {
            BoxEffect.Shield, BoxEffect.Teleport, BoxEffect.SpeedBoost, BoxEffect.Freeze,
            BoxEffect.Lightning, BoxEffect.Soap   // no LOSER BOOST box: a SPEED BOOST turns into it for a runner far behind
        };

        /// <summary>Every effect lasts this long (or until it's used up / the next box).</summary>
        public const float EffectSeconds = 30f;
        /// <summary>FREEZE on the full track: stuck in a block of ice this long (cracks a second before the end).</summary>
        public const float FreezeSeconds = 4f, SprintFreezeSeconds = 2f;   // (sprint: 3 -> 2 s, developer 2026-11-14)
        /// <summary>On the straight, this FREEZE of a run (and every later one) freezes every rival instead of you (ICE STORM).</summary>
        public const int FreezeOthersFrom = 3;
        /// <summary>SPRINT 1 KM: every PINK SOAP you open makes you this much faster until the run ends (no limit).</summary>
        public const float SoapSpeedStep = 0.10f;
        public const float TeleportMeters = 25f;
        /// <summary>Second life: you come back this far behind where you crashed.</summary>
        public const float SecondLifeBack = 10f;
        /// <summary>LIGHTNING: strikes this many other runners; each is stunned this long (keeping its effect).
        /// Everyone within SplashMeters of a strike is slowed by SplashSlowStep for the same time - per strike.</summary>
        public const int LightningTargets = 3;
        /// <summary>SHIELD: this many can be stacked (one bubble each).</summary>
        public const int MaxShields = 3;
        /// <summary>LIGHTNING only strikes among the leading share of the rivals still running (the last ones are safe).</summary>
        public const float LightningShare = 0.8f;
        /// <summary>How many of this many runners still running lightning may pick from: rounded down, so with two
        /// or more the last one is always safe, but a lone rival can still be struck.</summary>
        public static int LightningPool(int running) { return Mathf.Min(running, Mathf.Max(1, Mathf.FloorToInt(running * LightningShare + 0.001f))); }
        public const float StunSeconds = 1f, SplashMeters = 4f, SplashSlowStep = 0.2f;
        /// <summary>LOSER BOOST: with 5+ runners it switches on if at least LoserShare of the rivals still in the race
        /// are ahead when you open it (4 or fewer: only for the last place); then +LoserMax / rivals for every runner
        /// ahead (the step fixed at opening, the count live), for LoserSeconds - the last place always gets +200%.</summary>
        public const float LoserMax = 2f, LoserShare = 0.75f, LoserSeconds = 20f;
        /// <summary>LOSER BOOST gives +0% while you are this close behind the front-most runner (it carries you up to the
        /// leader, never past), and pushes again once the gap is wider.</summary>
        public const float LoserCatchUp = 10f;
        /// <summary>Below this many rivals (4 runners or fewer) LOSER BOOST is for the last place only.</summary>
        public const int LoserMinRivals = 4;

        /// <summary>Does a runner with `ahead` of `rivals` in front qualify for LOSER BOOST?</summary>
        public static bool LoserQualifies(int ahead, int rivals)
        {
            if (rivals <= 0) return false;
            if (rivals < LoserMinRivals) return ahead >= rivals;
            return ahead >= LoserShare * rivals - 0.001f;
        }
        /// <summary>PINK SOAP: thrown somewhere this far ahead of the runner who opened the box.</summary>
        public const float SoapMinAhead = 40f, SoapMaxAhead = 80f;

        /// <summary>The boxes on the MARATHON 10 KM: nobody can hurt anyone, everyone collects speed.</summary>
        public static readonly BoxEffect[] Marathon = { BoxEffect.Stamina, BoxEffect.SpeedBoost };
        /// <summary>MARATHON: the share of boxes that are STAMINA (the rest are SPEED BOOST).</summary>
        public const float MarathonStaminaChance = 0.65f;
        /// <summary>STAMINA: each one adds this much to your speed (random between) until the run ends.</summary>
        public const float StaminaMin = 0.01f, StaminaMax = 0.025f;
        /// <summary>MARATHON SPEED BOOST: kept until you fire it; one = x1.5, each more +0.06 (developer: worth taking early too; ~90 taken -> ~x6.9); fired once, for this long.</summary>
        public const float MarathonBoostBase = 1.5f, MarathonBoostStep = 0.06f, MarathonBoostSeconds = 15f;

        /// <summary>A random MARATHON box effect.</summary>
        public static BoxEffect RandomMarathon() { return UnityEngine.Random.value < MarathonStaminaChance ? BoxEffect.Stamina : BoxEffect.SpeedBoost; }

        public static BoxEffect[] PoolFor(bool sprint) { return sprint ? Sprint : All; }

        /// <summary>A random box effect for this kind of track.</summary>
        public static BoxEffect Random(bool sprint)
        {
            var pool = PoolFor(sprint);
            return pool[UnityEngine.Random.Range(0, pool.Length)];
        }

        /// <summary>A random box effect, except the given one (e.g. TELEPORT when there's nowhere to land).</summary>
        public static BoxEffect RandomExcept(BoxEffect not, bool sprint = false)
        {
            BoxEffect e;
            do e = Random(sprint); while (e == not);
            return e;
        }

        /// <summary>How long an effect lasts (sprints have shorter, sharper versions of some).</summary>
        public static float Seconds(BoxEffect e, bool sprint)
        {
            switch (e)
            {
                case BoxEffect.Freeze: return sprint ? SprintFreezeSeconds : FreezeSeconds;
                case BoxEffect.SpeedBoost: return sprint ? 15f : EffectSeconds;
                case BoxEffect.LoserBoost: return LoserSeconds;
            }
            return EffectSeconds;
        }

        /// <summary>SPEED BOOST: run this much faster than the track speed there (on the straight: shorter but stronger).</summary>
        public static float SpeedBoostFactor(bool sprint) { return sprint ? 1.6f : 1.2f; }

        /// <summary>Short message shown when you get it.</summary>
        public static string Title(BoxEffect e)
        {
            switch (e)
            {
                case BoxEffect.Shield: return "SHIELD";
                case BoxEffect.DoubleJump: return "DOUBLE JUMP";
                case BoxEffect.Fog: return "FOG";
                case BoxEffect.Teleport: return "TELEPORT +25 m";
                case BoxEffect.SecondLife: return "SECOND LIFE";
                case BoxEffect.SpeedBoost: return "SPEED BOOST";
                case BoxEffect.Freeze: return "FROZEN!";
                case BoxEffect.Lightning: return "LIGHTNING!";
                case BoxEffect.LoserBoost: return "LOSER BOOST";
                case BoxEffect.Soap: return "PINK SOAP";
                case BoxEffect.Stamina: return "STAMINA";
            }
            return "";
        }

        /// <summary>One line explaining it.</summary>
        public static string Hint(BoxEffect e, bool sprint = false)
        {
            switch (e)
            {
                case BoxEffect.SpeedBoost: return sprint ? "60% faster for 15 seconds" : "20% faster for 30 seconds";
                case BoxEffect.Freeze: if (sprint) return "Stuck in ice for " + SprintFreezeSeconds.ToString("0") + " seconds"; break;
                case BoxEffect.Lightning: return "Struck 3 rivals: 1 s stun";
                case BoxEffect.LoserBoost: return "Far behind: up to +200% speed, less for each runner you pass - 20 seconds";
                case BoxEffect.Soap: return "Thrown 40-80 m ahead - the first rival to step on it slips";
                case BoxEffect.Stamina: return "Faster until the finish - it adds up";
            }
            switch (e)
            {
                case BoxEffect.Shield: return "Takes one hit - stacks up to 3 - stays with other boxes - 30 s";
                case BoxEffect.DoubleJump: return "Tap again in the air - for 30 seconds";
                case BoxEffect.Fog: return "You can't see far for 30 seconds";
                case BoxEffect.Teleport: return "Jumped 25 m ahead";
                case BoxEffect.SecondLife: return "Crash and come back before the obstacle - 30 seconds";
                case BoxEffect.Freeze: return "Stuck in ice for 4 seconds";
            }
            return "";
        }

        public static Color ColorOf(BoxEffect e)
        {
            switch (e)
            {
                case BoxEffect.Shield: return new Color(0.5f, 0.9f, 1f);
                case BoxEffect.DoubleJump: return new Color(0.4f, 1f, 0.72f);
                case BoxEffect.Fog: return new Color(0.82f, 0.84f, 0.95f);
                case BoxEffect.Teleport: return new Color(1f, 0.4f, 0.9f);
                case BoxEffect.SecondLife: return new Color(1f, 0.36f, 0.42f);
                case BoxEffect.SpeedBoost: return MJArena.UI.NeonUI.Cyan;
                case BoxEffect.Freeze: return new Color(0.75f, 0.92f, 1f);
                case BoxEffect.Lightning: return new Color(1f, 0.95f, 0.45f);
                case BoxEffect.LoserBoost: return new Color(1f, 0.58f, 0.2f);
                case BoxEffect.Soap: return new Color(1f, 0.55f, 0.85f);
                case BoxEffect.Stamina: return new Color(1f, 0.78f, 0.25f);
            }
            return Color.white;
        }

        public static Sfx SoundOf(BoxEffect e)
        {
            switch (e)
            {
                case BoxEffect.Shield: return Sfx.FxShield;
                case BoxEffect.DoubleJump: return Sfx.FxDouble;
                case BoxEffect.Fog: return Sfx.FxFog;
                case BoxEffect.Teleport: return Sfx.FxTeleport;
                case BoxEffect.SecondLife: return Sfx.FxLife;
                case BoxEffect.SpeedBoost: return Sfx.FxBoost;
                case BoxEffect.Freeze: return Sfx.FxFreeze;
                case BoxEffect.Lightning: return Sfx.Explosion;
                case BoxEffect.LoserBoost: return Sfx.FxBoost;
                case BoxEffect.Soap: return Sfx.FxThaw;
                case BoxEffect.Stamina: return Sfx.Stamina;
            }
            return Sfx.Click;
        }
    }

    /// <summary>
    /// "?" box on the track. Each runner can take it once; what's inside is decided at random the moment
    /// you take it (nobody - bots included - knows beforehand). Shows as taken only for your own runner.
    /// </summary>
    public class MysteryBox : MonoBehaviour
    {
        readonly HashSet<RunnerController> takenBy = new HashSet<RunnerController>();
        /// <summary>Every box on the track now, in the order built (GALAXY RUN: swept at high speed, read by bots).</summary>
        public static readonly List<MysteryBox> Live = new List<MysteryBox>();
        void OnEnable() { Live.Add(this); }
        void OnDisable() { Live.Remove(this); }
        Transform body;
        float phase;
        bool hiddenForMe;

        void Awake()
        {
            body = transform.Find("Body");
            phase = transform.position.x * 0.37f;
        }

        public bool TryTake(RunnerController r)
        {
            if (!takenBy.Add(r)) return false;
            if (r.isLocalPlayer && body != null)
            {
                hiddenForMe = true;
                body.gameObject.SetActive(false);
                Explosion.Spawn(transform.position, new Color(0.95f, 0.55f, 1f), 1.4f, 0.35f);
            }
            return true;
        }

        public bool TakenBy(RunnerController r) { return takenBy.Contains(r); }

        void Update()
        {
            if (body == null || hiddenForMe) return;
            float t = Time.time * 2.2f + phase;
            body.localPosition = new Vector3(0f, Mathf.Sin(t) * 0.12f, 0f);
            float s = 1f + Mathf.Sin(t * 1.7f) * 0.05f;
            body.localScale = new Vector3(s, s, 1f);
        }
    }

    /// <summary>A quick neon ring that grows and fades (box pickup, pink orb explosion).</summary>
    public class Explosion : MonoBehaviour
    {
        LineRenderer[] rings;
        float life, radius, age;
        Color color;

        public static void Spawn(Vector3 at, Color color, float radius, float seconds)
        {
            var go = new GameObject("Explosion");
            go.transform.position = at;
            var e = go.AddComponent<Explosion>();
            e.color = color; e.radius = radius; e.life = seconds;
            e.rings = new[]
            {
                NeonDraw.Line(go.transform, "Ring", NeonDraw.Hdr(color, 3f), 0.12f, true, NeonDraw.CirclePoints(Vector2.zero, 1f, 24), 30),
                NeonDraw.Line(go.transform, "Ring2", NeonDraw.Hdr(color, 2f), 0.07f, true, NeonDraw.CirclePoints(Vector2.zero, 1f, 8), 30),
            };
            e.Apply(0f);
            Particles.Explosion(at, color, radius);   // sparks and smoke around the rings
        }

        void Apply(float k)
        {
            float r1 = Mathf.Lerp(0.2f, radius, Mathf.Sqrt(k)), r2 = r1 * 0.6f;
            rings[0].transform.localScale = new Vector3(r1, r1, 1f);
            rings[1].transform.localScale = new Vector3(r2, r2, 1f);
            rings[1].transform.localRotation = Quaternion.Euler(0f, 0f, k * 180f);
            float w = 1f - k;
            rings[0].widthMultiplier = 0.14f * w + 0.01f;
            rings[1].widthMultiplier = 0.09f * w + 0.01f;
        }

        void Update()
        {
            age += Time.deltaTime;
            float k = Mathf.Clamp01(age / life);
            Apply(k);
            if (k >= 1f) Destroy(gameObject);
        }
    }
}
