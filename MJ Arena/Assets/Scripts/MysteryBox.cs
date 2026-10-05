using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>What a mystery box gave you. Boxes give no points - only a (mostly helpful) effect.
    /// One effect at a time: a new box replaces the old one.</summary>
    public enum BoxEffect { None, Shield, DoubleJump, Fog, Teleport, SafetyNet, SecondLife, Glide, JumpGuide }

    public static class BoxEffects
    {
        public static readonly BoxEffect[] All =
        {
            BoxEffect.Shield, BoxEffect.DoubleJump, BoxEffect.Fog, BoxEffect.Teleport,
            BoxEffect.SafetyNet, BoxEffect.SecondLife, BoxEffect.Glide, BoxEffect.JumpGuide
        };

        /// <summary>Every effect lasts this long (or until it's used up / the next box).</summary>
        public const float EffectSeconds = 30f;
        public const float TeleportMeters = 25f;
        /// <summary>Second life: you come back this far behind where you crashed.</summary>
        public const float SecondLifeBack = 10f;
        /// <summary>Glide: the slowest you fall while holding the button.</summary>
        public const float GlideFallSpeed = 2.2f;

        /// <summary>A random box effect, except the given one (e.g. TELEPORT when there's nowhere to land).</summary>
        public static BoxEffect RandomExcept(BoxEffect not)
        {
            BoxEffect e;
            do e = All[Random.Range(0, All.Length)]; while (e == not);
            return e;
        }

        /// <summary>Short message shown when you get it.</summary>
        public static string Title(BoxEffect e)
        {
            switch (e)
            {
                case BoxEffect.Shield: return "SHIELD";
                case BoxEffect.DoubleJump: return "DOUBLE JUMP";
                case BoxEffect.Fog: return "FOG";
                case BoxEffect.Teleport: return "TELEPORT +25 m";
                case BoxEffect.SafetyNet: return "SAFETY NET";
                case BoxEffect.SecondLife: return "SECOND LIFE";
                case BoxEffect.Glide: return "GLIDE";
                case BoxEffect.JumpGuide: return "JUMP GUIDE";
            }
            return "";
        }

        /// <summary>One line explaining it.</summary>
        public static string Hint(BoxEffect e)
        {
            switch (e)
            {
                case BoxEffect.Shield: return "Survives one hit by spikes, saws or a door - 30 seconds";
                case BoxEffect.DoubleJump: return "Tap again in the air - for 30 seconds";
                case BoxEffect.Fog: return "You can't see far for 30 seconds";
                case BoxEffect.Teleport: return "Jumped 25 m ahead";
                case BoxEffect.SafetyNet: return "Fall into a pit and bounce back out - 30 seconds";
                case BoxEffect.SecondLife: return "Crash and come back 10 m behind - 30 seconds";
                case BoxEffect.Glide: return "Hold in the air to float down - for 30 seconds";
                case BoxEffect.JumpGuide: return "Shows where a full jump lands - for 30 seconds";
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
                case BoxEffect.SafetyNet: return new Color(0.55f, 1f, 0.3f);
                case BoxEffect.SecondLife: return new Color(1f, 0.36f, 0.42f);
                case BoxEffect.Glide: return new Color(0.65f, 0.75f, 1f);
                case BoxEffect.JumpGuide: return new Color(1f, 0.82f, 0.24f);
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
                case BoxEffect.SafetyNet: return Sfx.FxNet;
                case BoxEffect.SecondLife: return Sfx.FxLife;
                case BoxEffect.Glide: return Sfx.FxGlide;
                case BoxEffect.JumpGuide: return Sfx.FxGuide;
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
