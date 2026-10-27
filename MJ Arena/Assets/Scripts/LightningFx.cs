using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// LIGHTNING (a sprint box) as seen on screen: a jagged neon bolt from the sky onto a runner, a flash
    /// and a ring on the ground. Drawn on every player's screen (online through NetPlayer.RPC_Zap).
    /// </summary>
    public class LightningFx : MonoBehaviour
    {
        public static readonly Color BoltColor = new Color(1f, 0.95f, 0.45f);
        const float Life = 0.4f, Height = 14f;
        const int Points = 12;

        LineRenderer bolt, glow;
        readonly Vector3[] pts = new Vector3[Points];
        float age, nextJitter;

        /// <summary>A bolt striking this world position (a runner's centre).</summary>
        public static void Strike(Vector3 at)
        {
            var go = new GameObject("Lightning");
            go.transform.position = at;
            var fx = go.AddComponent<LightningFx>();
            fx.glow = NeonDraw.Line(go.transform, "Glow", NeonDraw.Hdr(BoltColor, 1.6f, 0.45f), 0.35f, false, new Vector3[Points], 31);
            fx.bolt = NeonDraw.Line(go.transform, "Bolt", NeonDraw.Hdr(Color.white, 3.5f), 0.11f, false, new Vector3[Points], 32);
            fx.Jag();
            Explosion.Spawn(at, BoltColor, 2.2f, 0.35f);
        }

        /// <summary>A new zig-zag from the sky down to the target (re-drawn a few times so it crackles).</summary>
        void Jag()
        {
            for (int i = 0; i < Points; i++)
            {
                float t = i / (float)(Points - 1);
                float side = i == 0 || i == Points - 1 ? 0f : Random.Range(-0.55f, 0.55f) * (1f - t * 0.6f);
                pts[i] = new Vector3(side, Height * (1f - t), 0f);
            }
            bolt.SetPositions(pts);
            glow.SetPositions(pts);
            nextJitter = age + 0.06f;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= Life) { Destroy(gameObject); return; }
            if (age >= nextJitter) Jag();
            float k = 1f - age / Life;
            bolt.widthMultiplier = k;
            glow.widthMultiplier = k;
        }
    }
}
