using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Unity particle systems in the neon style: soft glowing sparks, smoke, dark flames, stars and confetti,
    /// with their little textures made in code. Used on top of the line drawings (explosions, crashes, the
    /// finish, the Dark Mage effects). Fewer particles when GLOW is off (weaker phones).
    /// </summary>
    public static class Particles
    {
        public enum Tex { Spark, Smoke, Flame, Star, Square, Spear }

        static Material[] materials;

        /// <summary>How many particles to make: all of them with GLOW on, a third without.</summary>
        public static float Density { get { return GameSettings.Glow ? 1f : 0.33f; } }

        public static Material Mat(Tex t)
        {
            if (materials == null) materials = new Material[6];
            int i = (int)t;
            if (materials[i] != null) return materials[i];
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            float glow = t == Tex.Smoke ? 1f : (t == Tex.Flame ? 2.2f : 2.6f);   // HDR: the bloom makes them glow
            materials[i] = new Material(shader) { mainTexture = MakeTexture(t), color = new Color(glow, glow, glow, 1f) };
            return materials[i];
        }

        static Texture2D MakeTexture(Tex t)
        {
            int w = t == Tex.Spear ? 64 : 32, h = t == Tex.Flame ? 48 : (t == Tex.Spear ? 16 : 32);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 1f, d = Mathf.Sqrt(u * u + v * v);
                    Color c = Color.white;
                    switch (t)
                    {
                        case Tex.Spark:   // a bright core with a soft halo
                            c.a = Mathf.Clamp01(Mathf.Pow(1f - Mathf.Clamp01(d), 2.2f) * 1.4f);
                            break;
                        case Tex.Smoke:   // a soft round puff
                            c.a = Mathf.Clamp01(1f - d) * 0.55f;
                            break;
                        case Tex.Star:    // four thin rays and a dot
                            c.a = Mathf.Clamp01(Mathf.Max(Mathf.Max(0f, 1f - Mathf.Abs(u) * 9f) * (1f - Mathf.Abs(v)), Mathf.Max(0f, 1f - Mathf.Abs(v) * 9f) * (1f - Mathf.Abs(u))) + Mathf.Max(0f, 1f - d * 3f));
                            break;
                        case Tex.Spear:   // a flying spear: gold shaft, the tip (left, it flies backwards) on fire
                        {
                            float fx = (x + 0.5f) / w, fy = Mathf.Abs(v);
                            if (fx < 0.28f)
                            {
                                float fire = Mathf.Clamp01(1f - fy * (1.4f + (0.28f - fx) * 4f));
                                c = Color.Lerp(new Color(1f, 0.25f, 0.1f), new Color(1f, 0.85f, 0.3f), fx / 0.28f);
                                c.a = fire;
                            }
                            else
                            {
                                c = Color.Lerp(new Color(1f, 0.79f, 0.29f), new Color(0.8f, 0.5f, 0.2f), fx);
                                c.a = Mathf.Clamp01((0.18f - fy) * 12f);
                            }
                            break;
                        }
                        case Tex.Square:  // a little card / shard with soft edges
                            c.a = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) * 6f);
                            break;
                        default:          // a dark flame: a teardrop, near-black inside, a glowing light-blue rim
                        {
                            float fv = (y + 0.5f) / h;
                            float half = 0.95f * Mathf.Sqrt(Mathf.Clamp01(fv * 1.8f)) * Mathf.Pow(1f - fv, 0.9f);
                            float fd = half > 0.001f ? Mathf.Abs(u) / half : 2f;
                            float edge = Mathf.SmoothStep(0.5f, 0.92f, Mathf.Max(fd, 1f - fv * 3f));
                            c = Color.Lerp(new Color(0.02f, 0.03f, 0.09f), new Color(0.35f, 0.62f, 1f), edge);
                            c.a = 1f - Mathf.SmoothStep(0.8f, 1f, fd);
                            break;
                        }
                    }
                    tex.SetPixel(x, y, c);
                }
            tex.Apply();
            return tex;
        }

        /// <summary>A particle system ready to tweak: no emission yet, flat in the 2D plane, sorted with the neon lines.</summary>
        public static ParticleSystem Create(Transform parent, Vector3 localPos, Tex tex, int sortingOrder, bool loop)
        {
            var go = new GameObject("Particles");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = loop;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;
            if (!loop) main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;   // the XY plane: particles fly across the screen
            shape.radius = 0.1f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade();
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sharedMaterial = Mat(tex);
            rend.sortingOrder = sortingOrder;
            return ps;
        }

        static Gradient fade;
        static Gradient Fade()
        {
            if (fade != null) return fade;
            fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            return fade;
        }

        static void Shrink(ParticleSystem ps, float end)
        {
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, end));
        }

        /// <summary>A one-shot burst flying out from a point.</summary>
        public static ParticleSystem Burst(Vector3 at, Color color, int count, float speed, float size, float life, Tex tex, float gravity = 0f, int order = 31)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(count * Density));
            var ps = Create(null, at, tex, order, false);
            var main = ps.main;
            main.duration = 0.1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = color;
            main.gravityModifier = gravity;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var em = ps.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)n) });
            var limit = ps.limitVelocityOverLifetime;   // flies out fast, slows down
            limit.enabled = true;
            limit.dampen = 0.08f;
            limit.limit = 0.2f;
            Shrink(ps, 0.2f);
            ps.Play();
            return ps;
        }

        // ---------- the general effects ----------

        /// <summary>Explosions (box opened, shield broke, a bomb...): sparks and a puff of smoke in its colour.</summary>
        public static void Explosion(Vector3 at, Color color, float radius)
        {
            Burst(at, color, Mathf.RoundToInt(10 + radius * 8f), 3f + radius * 3f, 0.22f, 0.6f, Tex.Spark);
            Burst(at, new Color(color.r * 0.6f, color.g * 0.6f, color.b * 0.6f, 0.6f), 6, 1.2f + radius * 0.5f, 0.9f, 0.8f, Tex.Smoke, -0.05f, 29);
        }

        /// <summary>A stickman breaks apart: sparks and little neon shards in its colour.</summary>
        public static void Crash(Vector3 at, Color color)
        {
            Burst(at, color, 26, 8f, 0.2f, 0.7f, Tex.Spark, 0.6f);
            Burst(at, color, 12, 5f, 0.16f, 1f, Tex.Square, 1.2f);
        }

        /// <summary>Crossing the finish line: fireworks and confetti.</summary>
        public static void Finish(Vector3 at)
        {
            Color[] cc = { new Color(1f, 0.85f, 0.25f), new Color(0.13f, 0.9f, 1f), new Color(1f, 0.24f, 0.66f), new Color(0.35f, 1f, 0.45f) };
            for (int i = 0; i < 3; i++)
                Burst(at + new Vector3(Random.Range(-1.5f, 2.5f), Random.Range(2f, 4f), 0f), cc[i], 22, 5f, 0.22f, 0.9f, Tex.Star, 0.4f);
            var conf = Burst(at + new Vector3(0f, 1f, 0f), cc[3], 30, 6f, 0.18f, 1.4f, Tex.Square, 1f);
            var main = conf.main;
            main.startColor = new ParticleSystem.MinMaxGradient(cc[0], cc[2]);   // mixed colours
        }

        // ---------- DARK MAGE ----------

        /// <summary>Dark flames rising off a shape (looping; switch with `emission.enabled`).</summary>
        public static ParticleSystem DarkFlames(Transform parent, Vector3 localPos, float rate, Vector3 boxSize, float rise, float size, int order)
        {
            var ps = Create(parent, localPos, Tex.Flame, order, true);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var em = ps.emission;
            em.rateOverTime = rate * Density;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            vel.y = new ParticleSystem.MinMaxCurve(rise * 0.5f, rise);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var col = ps.colorOverLifetime;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var size2 = ps.sizeOverLifetime;
            size2.enabled = true;
            size2.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0.1f)));
            var noise = ps.noise;   // they lick and sway like fire
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 2.5f;
            noise.scrollSpeed = 1.5f;
            ps.Play();
            return ps;
        }

        /// <summary>Glowing motes drifting around something magic (looping): spell books, the rune circle.</summary>
        public static ParticleSystem Motes(Transform parent, Vector3 localPos, float rate, float radius, Color color, int order)
        {
            var ps = Create(parent, localPos, Tex.Spark, order, true);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startColor = color;
            main.gravityModifier = -0.05f;
            var em = ps.emission;
            em.rateOverTime = rate * Density;
            var shape = ps.shape;
            shape.radius = radius;
            Shrink(ps, 0.3f);
            ps.Play();
            return ps;
        }

        // ---------- SPARTAN ----------

        /// <summary>Small flaming spears left behind at chest height, flying backwards and fading (looping).</summary>
        public static ParticleSystem SpartanSpears(Transform parent, Vector3 localPos, int order)
        {
            var ps = Create(parent, localPos, Tex.Spear, order, true);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.6f);
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.8f, 1f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.2f, 0.24f);
            main.startSizeZ = 1f;
            var em = ps.emission;
            em.rateOverTime = 7f * Density;   // about one every 0.15 s
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.1f, 0.5f, 0.01f);   // about a torso's height
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-3f, -2f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var col = ps.colorOverLifetime;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.6f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0.5f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var noise = ps.noise;   // the flames flicker
            noise.enabled = true;
            noise.strength = 0.15f;
            noise.frequency = 4f;
            ps.Play();
            return ps;
        }

        /// <summary>Gold shards flying off (a shield shattering).</summary>
        public static void GoldShards(Vector3 at)
        {
            Burst(at, Cosmetics.SpartaGold, 20, 7f, 0.18f, 0.8f, Tex.Square, 1.2f);
            Burst(at, Cosmetics.HotGold, 14, 5f, 0.2f, 0.5f, Tex.Spark);
        }

        /// <summary>Particles that circle a centre while they live (galaxy stars, the flame spiral).</summary>
        public static void Orbit(ParticleSystem ps, float orbitalSpeed, float radial)
        {
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(orbitalSpeed);
            vel.radial = new ParticleSystem.MinMaxCurve(radial);
        }
    }
}
