using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// JUMP GUIDE (mystery box): a dotted arc showing where a full jump from right here would go,
    /// with a ring where it lands - red if that jump ends in a hazard, a wall or a pit.
    /// Only drawn for your own runner.
    /// </summary>
    public class JumpGuide : MonoBehaviour
    {
        const int Dots = 40;
        static readonly Color Good = new Color(1f, 0.82f, 0.24f);
        static readonly Color Bad = new Color(1f, 0.3f, 0.35f);

        RunnerController runner;
        readonly Vector3[] path = new Vector3[Dots + 2];
        LineRenderer[] dots;
        LineRenderer endRing;
        Material goodMat, badMat;
        bool visible;
        float alpha;

        public static JumpGuide Create(RunnerController r)
        {
            var go = new GameObject("JumpGuide");
            var g = go.AddComponent<JumpGuide>();
            g.runner = r;
            g.Build();
            return g;
        }

        void Build()
        {
            goodMat = NeonDraw.GetMaterial(NeonDraw.Hdr(Good, 2f, 0.9f));
            badMat = NeonDraw.GetMaterial(NeonDraw.Hdr(Bad, 2.4f, 0.95f));
            dots = new LineRenderer[Dots];
            var dot = NeonDraw.CirclePoints(Vector2.zero, 0.035f, 6);
            for (int i = 0; i < Dots; i++)
            {
                dots[i] = NeonDraw.Line(transform, "Dot", NeonDraw.Hdr(Good, 2f, 0.9f), 0.07f, true, dot, 25);
                dots[i].gameObject.SetActive(false);
            }
            endRing = NeonDraw.Line(transform, "Landing", NeonDraw.Hdr(Good, 2f, 0.9f), 0.06f, true, NeonDraw.CirclePoints(Vector2.zero, 0.32f, 18), 25);
            endRing.gameObject.SetActive(false);
        }

        public void Show(bool on) { visible = on; }

        void LateUpdate()
        {
            if (runner == null) { Destroy(gameObject); return; }
            alpha = Mathf.MoveTowards(alpha, visible ? 1f : 0f, Time.deltaTime * 8f);
            if (alpha <= 0f)
            {
                for (int i = 0; i < Dots; i++) if (dots[i].gameObject.activeSelf) dots[i].gameObject.SetActive(false);
                if (endRing.gameObject.activeSelf) endRing.gameObject.SetActive(false);
                return;
            }

            bool deadly;
            int n = runner.PredictJump(path, out deadly);
            var mat = deadly ? badMat : goodMat;
            // the points come every ~3 physics steps; skip the very first one (inside your feet)
            for (int i = 0; i < Dots; i++)
            {
                int pi = i + 1;
                bool on = pi < n - 1;
                if (dots[i].gameObject.activeSelf != on) dots[i].gameObject.SetActive(on);
                if (!on) continue;
                dots[i].transform.position = path[pi];
                float s = alpha * (deadly && pi > n - 6 ? 1.3f : 1f);
                dots[i].transform.localScale = new Vector3(s, s, 1f);
                if (dots[i].sharedMaterial != mat) dots[i].sharedMaterial = mat;
            }
            bool ring = n > 1;
            if (endRing.gameObject.activeSelf != ring) endRing.gameObject.SetActive(ring);
            if (ring)
            {
                endRing.transform.position = path[n - 1];
                float pulse = 1f + Mathf.Sin(Time.time * 9f) * 0.12f;
                endRing.transform.localScale = new Vector3(alpha * pulse, alpha * pulse, 1f);
                if (endRing.sharedMaterial != mat) endRing.sharedMaterial = mat;
            }
        }
    }
}
