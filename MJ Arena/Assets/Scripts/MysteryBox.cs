using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>What a mystery box gave you besides its points. Only one effect at a time: a new box replaces
    /// the old one. Points always come: +1 for the first box of the run, +2 for the second ... up to +5 each.</summary>
    public enum BoxEffect { None, DoublePoints, Fast, Slow, HighJumps, LowJumps, Shield, DoubleJump, Fog, Teleport }

    public static class BoxEffects
    {
        public static readonly BoxEffect[] All =
        {
            BoxEffect.DoublePoints, BoxEffect.Fast, BoxEffect.Slow, BoxEffect.HighJumps, BoxEffect.LowJumps,
            BoxEffect.Shield, BoxEffect.DoubleJump, BoxEffect.Fog, BoxEffect.Teleport
        };

        public const float FastSeconds = 5f, SlowSeconds = 5f, DoubleJumpSeconds = 8f, FogSeconds = 5f;
        public const int JumpCount = 3;
        public const float TeleportMeters = 25f;
        public const int MaxBoxPoints = 5;

        /// <summary>Points for the n-th box of a run (1-based): 1, 2, 3, 4, 5, 5, 5...</summary>
        public static int PointsFor(int nth) { return Mathf.Clamp(nth, 1, MaxBoxPoints); }

        /// <summary>Short message shown when you get it.</summary>
        public static string Title(BoxEffect e)
        {
            switch (e)
            {
                case BoxEffect.DoublePoints: return "DOUBLE POINTS";
                case BoxEffect.Fast: return "SPEED x2";
                case BoxEffect.Slow: return "SLOW MOTION";
                case BoxEffect.HighJumps: return "3 SUPER JUMPS";
                case BoxEffect.LowJumps: return "3 TINY JUMPS";
                case BoxEffect.Shield: return "SHIELD";
                case BoxEffect.DoubleJump: return "DOUBLE JUMP";
                case BoxEffect.Fog: return "FOG";
                case BoxEffect.Teleport: return "TELEPORT +25 m";
            }
            return "";
        }

        /// <summary>One line explaining it.</summary>
        public static string Hint(BoxEffect e)
        {
            switch (e)
            {
                case BoxEffect.DoublePoints: return "This box's points are doubled";
                case BoxEffect.Fast: return "Everything twice as fast for 5 seconds";
                case BoxEffect.Slow: return "Slow motion for 5 seconds - more time to react";
                case BoxEffect.HighJumps: return "Your next 3 jumps go twice as high";
                case BoxEffect.LowJumps: return "Your next 3 jumps are half as high";
                case BoxEffect.Shield: return "Survives one hit by spikes, saws or a door";
                case BoxEffect.DoubleJump: return "Tap again in the air - for 8 seconds";
                case BoxEffect.Fog: return "You can't see far for 5 seconds";
                case BoxEffect.Teleport: return "Jumped 25 m ahead";
            }
            return "";
        }

        public static Color ColorOf(BoxEffect e)
        {
            switch (e)
            {
                case BoxEffect.DoublePoints: return new Color(1f, 0.82f, 0.24f);
                case BoxEffect.Fast: return new Color(0.13f, 0.9f, 1f);
                case BoxEffect.Slow: return new Color(0.65f, 0.45f, 1f);
                case BoxEffect.HighJumps: return new Color(0.55f, 1f, 0.3f);
                case BoxEffect.LowJumps: return new Color(1f, 0.55f, 0.2f);
                case BoxEffect.Shield: return new Color(0.5f, 0.9f, 1f);
                case BoxEffect.DoubleJump: return new Color(0.4f, 1f, 0.72f);
                case BoxEffect.Fog: return new Color(0.82f, 0.84f, 0.95f);
                case BoxEffect.Teleport: return new Color(1f, 0.4f, 0.9f);
            }
            return Color.white;
        }

        public static Sfx SoundOf(BoxEffect e)
        {
            switch (e)
            {
                case BoxEffect.DoublePoints: return Sfx.FxPoint;
                case BoxEffect.Fast: return Sfx.FxFast;
                case BoxEffect.Slow: return Sfx.FxSlow;
                case BoxEffect.HighJumps: return Sfx.FxHigh;
                case BoxEffect.LowJumps: return Sfx.FxLow;
                case BoxEffect.Shield: return Sfx.FxShield;
                case BoxEffect.DoubleJump: return Sfx.FxDouble;
                case BoxEffect.Fog: return Sfx.FxFog;
                case BoxEffect.Teleport: return Sfx.FxTeleport;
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
