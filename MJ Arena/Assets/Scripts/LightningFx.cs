using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// LIGHTNING (a sprint box) as seen on screen: a bolt from the sky onto a runner, a flash and a ring on
    /// the ground, in the caster's LIGHTNING style (a coloured bolt, a laser, a falling hammer or anvil...).
    /// Drawn on every player's screen (online through NetPlayer.RPC_Zap).
    /// </summary>
    public class LightningFx : MonoBehaviour
    {
        public static readonly Color BoltColor = new Color(1f, 0.95f, 0.45f);
        const float Life = 0.4f, DropLife = 0.7f, Height = 14f, DropSeconds = 0.22f;
        const int Points = 12;

        int style;
        LineRenderer[] bolts, glows;
        LineRenderer branch;
        Vector3[][] pts;
        readonly Vector3[] branchPts = new Vector3[4];
        Transform dropped;   // hammer / anvil
        float age, nextJitter, life, glowWidth, coreWidth;
        Color color;

        static readonly Color[] Rainbow =
        {
            new Color(1f, 0.25f, 0.3f), new Color(1f, 0.6f, 0.15f), new Color(1f, 0.92f, 0.25f),
            new Color(0.35f, 1f, 0.45f), new Color(0.3f, 0.6f, 1f), new Color(0.7f, 0.4f, 1f),
        };

        /// <summary>A strike on this world position (a runner's centre) in a LIGHTNING style.</summary>
        public static void Strike(Vector3 at, int style = 0)
        {
            var go = new GameObject("Lightning");
            go.transform.position = at;
            var fx = go.AddComponent<LightningFx>();
            fx.style = style;
            fx.color = style == 0 ? BoltColor : Cosmetics.ColorOf(CosmeticSlot.Lightning, style);
            if (style == 6) fx.color = Rainbow[Random.Range(0, Rainbow.Length)];
            fx.life = style == 7 || style == 8 ? DropLife : Life;
            if (style == 7 || style == 8) fx.MakeDrop();
            else fx.MakeBolts();
            Explosion.Spawn(at, fx.color, style == 9 ? 3.2f : 2.2f, 0.35f);
        }

        void MakeBolts()
        {
            int count = style == 9 ? 3 : 1;
            float core = style == 1 || style == 9 ? 0.16f : (style == 5 ? 0.14f : 0.11f);
            coreWidth = core;
            glowWidth = style == 1 || style == 5 ? 0.5f : 0.35f;
            bolts = new LineRenderer[count]; glows = new LineRenderer[count]; pts = new Vector3[count][];
            for (int b = 0; b < count; b++)
            {
                pts[b] = new Vector3[Points];
                glows[b] = NeonDraw.Line(transform, "Glow", NeonDraw.Hdr(color, 1.6f, 0.45f), glowWidth, false, new Vector3[Points], 31);
                bolts[b] = NeonDraw.Line(transform, "Bolt", NeonDraw.Hdr(style == 0 || style == 9 ? Color.white : Color.Lerp(color, Color.white, 0.5f), 3.5f), core, false, new Vector3[Points], 32);
            }
            if (style == 2) branch = NeonDraw.Line(transform, "Branch", NeonDraw.Hdr(color, 2.5f), 0.07f, false, branchPts, 32);
            Jag();
        }

        /// <summary>HAMMER / ANVIL: drops out of the sky onto the runner.</summary>
        void MakeDrop()
        {
            dropped = new GameObject("Drop").transform;
            dropped.SetParent(transform, false);
            var c = NeonDraw.Hdr(color, 2.2f);
            if (style == 7)
            {
                // a golden hammer, head down
                NeonDraw.Line(dropped, "Head", c, 0.09f, true, NeonDraw.RectPoints(new Vector2(0f, 0.95f), new Vector2(1.1f, 0.5f)), 31);
                NeonDraw.Line(dropped, "Handle", c, 0.09f, false, new[] { new Vector3(0f, 1.2f), new Vector3(0f, 2.6f) }, 31);
            }
            else
            {
                // a cartoon anvil
                NeonDraw.Line(dropped, "Anvil", c, 0.09f, true, new[]
                {
                    new Vector3(-0.45f, 0.75f), new Vector3(0.45f, 0.75f), new Vector3(0.3f, 0.95f), new Vector3(0.25f, 1.2f),
                    new Vector3(0.9f, 1.25f), new Vector3(0.75f, 1.5f), new Vector3(-0.6f, 1.5f), new Vector3(-0.6f, 1.2f), new Vector3(-0.3f, 0.95f),
                }, 31);
            }
            dropped.localPosition = new Vector3(0f, Height, 0f);
        }

        /// <summary>A new zig-zag from the sky down to the target (re-drawn a few times so it crackles).</summary>
        void Jag()
        {
            for (int b = 0; b < bolts.Length; b++)
            {
                float offset = bolts.Length > 1 ? (b - 1) * 0.9f : 0f;
                for (int i = 0; i < Points; i++)
                {
                    float t = i / (float)(Points - 1);
                    float side;
                    if (i == Points - 1) side = 0f;
                    else if (style == 5) side = 0f;                                                       // LASER: dead straight
                    else if (style == 3) side = Mathf.Sin(t * 14f + age * 40f) * 0.35f * (1f - t * 0.5f); // GREEN ACID: wavy
                    else if (style == 4) side = (i % 2 == 0 ? -0.7f : 0.7f) * (1f - t * 0.6f);            // ICE BOLT: sharp corners
                    else side = i == 0 ? 0f : Random.Range(-0.55f, 0.55f) * (1f - t * 0.6f);
                    pts[b][i] = new Vector3(side + offset * (1f - t), Height * (1f - t), 0f);
                }
                bolts[b].SetPositions(pts[b]);
                glows[b].SetPositions(pts[b]);
            }
            if (branch != null)
            {
                // PURPLE STORM: a fork splitting off halfway down
                Vector3 from = pts[0][Points / 2];
                branchPts[0] = from;
                for (int i = 1; i < branchPts.Length; i++) branchPts[i] = from + new Vector3(i * 0.45f + Random.Range(-0.1f, 0.1f), -i * 0.9f, 0f);
                branch.SetPositions(branchPts);
            }
            if (style == 6)
            {
                // RAINBOW: every crackle a new colour
                color = Rainbow[Random.Range(0, Rainbow.Length)];
                glows[0].sharedMaterial = NeonDraw.GetMaterial(NeonDraw.Hdr(color, 1.6f, 0.45f));
            }
            nextJitter = age + 0.06f;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= life) { Destroy(gameObject); return; }
            if (dropped != null)
            {
                // falls fast, lands with a bump, then fades
                float t = Mathf.Clamp01(age / DropSeconds);
                dropped.localPosition = new Vector3(0f, Height * (1f - t * t), 0f);
                if (t >= 1f) dropped.localScale = new Vector3(1.15f, 0.85f, 1f) * Mathf.Lerp(1f, 0.6f, (age - DropSeconds) / (life - DropSeconds));
                return;
            }
            if (age >= nextJitter) Jag();
            float k = 1f - age / life;
            // same fade as the classic bolt (which swells to a 1 m flash), scaled for the thicker styles
            for (int b = 0; b < bolts.Length; b++) { bolts[b].widthMultiplier = k * coreWidth / 0.11f; glows[b].widthMultiplier = k * glowWidth / 0.35f; }
            if (branch != null) branch.widthMultiplier = 0.07f * k;
        }
    }
}
