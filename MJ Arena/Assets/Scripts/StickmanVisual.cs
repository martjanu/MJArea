using UnityEngine;

namespace MJArena
{
    /// <summary>Draws and animates a neon stickman, and breaks it apart on death.</summary>
    public class StickmanVisual : MonoBehaviour
    {
        public Color color = new Color(0.13f, 0.9f, 1f);
        [Min(0f)] public float glow = 2.5f;
        public float lineWidth = 0.09f;
        [Range(0f, 1f)] public float alpha = 1f;
        [Tooltip("Running steps per meter.")]
        public float strideFrequency = 0.32f;

        const float HipY = -0.1f, NeckY = 0.42f, HeadR = 0.2f;
        const float Thigh = 0.42f, Shin = 0.42f, UpperArm = 0.3f, Forearm = 0.28f;

        LineRenderer head, torso, armL, armR, legL, legR;
        readonly Vector3[] headPts = new Vector3[16];   // reused: the head is redrawn every frame
        Color lineColor;
        float phase;
        bool grounded = true, running, shattered;
        float speed;

        void Awake()
        {
            // A runner cloned at runtime (bots) copies the original's already-built lines; drop them
            // so only this stickman's own, recolorable lines remain.
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i);
                if (child.GetComponent<LineRenderer>() != null) { child.SetParent(null); Destroy(child.gameObject); }
            }
            lineColor = NeonDraw.Hdr(color, glow, alpha);
            head = NeonDraw.Line(transform, "Head", lineColor, lineWidth, true, NeonDraw.CirclePoints(new Vector2(0f, 0.65f), HeadR), 20);
            torso = NeonDraw.Line(transform, "Torso", lineColor, lineWidth, false, new Vector3[2], 20);
            armL = NeonDraw.Line(transform, "ArmBack", lineColor, lineWidth, false, new Vector3[3], 19);
            armR = NeonDraw.Line(transform, "ArmFront", lineColor, lineWidth, false, new Vector3[3], 21);
            legL = NeonDraw.Line(transform, "LegBack", lineColor, lineWidth, false, new Vector3[3], 19);
            legR = NeonDraw.Line(transform, "LegFront", lineColor, lineWidth, false, new Vector3[3], 21);
            UpdatePose(0f);
        }

        /// <summary>Draw this stickman behind (negative) or in front of (positive) others.</summary>
        public void SetSortingOffset(int offset)
        {
            if (head == null) return;
            head.sortingOrder = 20 + offset; torso.sortingOrder = 20 + offset;
            armL.sortingOrder = 19 + offset; legL.sortingOrder = 19 + offset;
            armR.sortingOrder = 21 + offset; legR.sortingOrder = 21 + offset;
        }

        /// <summary>Changes the stickman color (other players are drawn in their own color).</summary>
        public void SetColor(Color newColor, float newGlow, float newAlpha)
        {
            color = newColor;
            glow = newGlow;
            alpha = newAlpha;
            lineColor = NeonDraw.Hdr(color, glow, alpha);
            if (head == null) return;
            var mat = NeonDraw.GetMaterial(lineColor);
            foreach (var lr in new[] { head, torso, armL, armR, legL, legR }) lr.sharedMaterial = mat;
        }

        /// <summary>Shows the whole stickman again after it was shattered.</summary>
        public void ResetVisual()
        {
            shattered = false;
            phase = 0f;
            if (head == null) return;
            foreach (var lr in new[] { head, torso, armL, armR, legL, legR }) lr.enabled = true;
            UpdatePose(0f);
        }

        public void SetState(bool isGrounded, float currentSpeed, bool isRunning)
        {
            grounded = isGrounded;
            speed = currentSpeed;
            running = isRunning;
        }

        /// <summary>Victory dance (after crossing the finish line).</summary>
        public bool Dancing { get; set; }

        void LateUpdate()
        {
            if (shattered) return;
            UpdatePose(Time.deltaTime);
        }

        void UpdatePose(float dt)
        {
            float lean = running ? Mathf.Clamp(speed * 0.014f, 0f, 0.2f) : 0f;
            Vector2 hip = new Vector2(0f, HipY);
            Vector2 neck = new Vector2(lean, NeckY);
            Vector2 shoulder = Vector2.Lerp(hip, neck, 0.9f);
            Vector2 headCenter = neck + new Vector2(lean * 0.4f, HeadR + 0.03f);

            torso.SetPosition(0, hip);
            torso.SetPosition(1, neck);
            head.SetPositions(NeonDraw.CirclePoints(headCenter, HeadR, headPts));

            float tB, kB, tF, kF, aB, eB, aF, eF;
            if (Dancing)
            {
                // arms up and waving, feet stepping side to side
                phase += dt * Mathf.PI * 2f * 1.6f;
                float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
                tF = 0.25f + s * 0.25f; kF = Mathf.Max(0f, s) * 0.9f;
                tB = -0.25f + s * 0.25f; kB = Mathf.Max(0f, -s) * 0.9f;
                aF = 2.6f + c * 0.35f; eF = -0.9f - c * 0.5f;
                aB = -2.6f + c * 0.35f; eB = 0.9f - c * 0.5f;
            }
            else if (!running)
            {
                tB = -0.12f; kB = 0f; tF = 0.12f; kF = 0f;
                aB = -0.15f; eB = 0.2f; aF = 0.15f; eF = 0.2f;
            }
            else if (grounded)
            {
                phase += dt * speed * strideFrequency * Mathf.PI * 2f;
                float s = Mathf.Sin(phase);
                tF = s * 0.8f; kF = Mathf.Max(0f, Mathf.Cos(phase)) * 1.3f + 0.1f;
                tB = -s * 0.8f; kB = Mathf.Max(0f, -Mathf.Cos(phase)) * 1.3f + 0.1f;
                aF = -s * 0.9f; eF = 1.4f;
                aB = s * 0.9f; eB = 1.4f;
            }
            else
            {
                tF = 1.0f; kF = 1.7f; tB = 0.25f; kB = 1.3f;
                aF = 2.3f; eF = 0.5f; aB = -0.9f; eB = 0.8f;
            }

            SetLimb(legR, hip, tF, Thigh, tF - kF, Shin);
            SetLimb(legL, hip, tB, Thigh, tB - kB, Shin);
            SetLimb(armR, shoulder, aF, UpperArm, aF + eF, Forearm);
            SetLimb(armL, shoulder, aB, UpperArm, aB + eB, Forearm);
        }

        // Angles are measured from straight down; positive = forward (+x).
        static void SetLimb(LineRenderer lr, Vector2 root, float a1, float len1, float a2, float len2)
        {
            Vector2 mid = root + new Vector2(Mathf.Sin(a1), -Mathf.Cos(a1)) * len1;
            Vector2 end = mid + new Vector2(Mathf.Sin(a2), -Mathf.Cos(a2)) * len2;
            lr.SetPosition(0, root);
            lr.SetPosition(1, mid);
            lr.SetPosition(2, end);
        }

        /// <summary>Breaks the stickman into flying neon pieces.</summary>
        public void Shatter(Vector2 velocity)
        {
            if (shattered) return;
            shattered = true;
            var runners = FindObjectsByType<RunnerController>(FindObjectsSortMode.None);

            foreach (var lr in new[] { head, torso, armL, armR, legL, legR })
            {
                int n = lr.positionCount;
                var pts = new Vector3[n];
                lr.GetPositions(pts);

                Vector3 center = Vector3.zero;
                for (int i = 0; i < n; i++) { pts[i] = transform.TransformPoint(pts[i]); center += pts[i]; }
                center /= n;

                Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                for (int i = 0; i < n; i++)
                {
                    pts[i] -= center;
                    min = Vector2.Min(min, pts[i]);
                    max = Vector2.Max(max, pts[i]);
                }

                var piece = new GameObject("StickmanPiece");
                piece.transform.position = center;
                NeonDraw.Line(piece.transform, lr.name, lineColor, lineWidth, lr.loop, pts, 20);

                var box = piece.AddComponent<BoxCollider2D>();
                box.size = Vector2.Max(max - min, new Vector2(0.1f, 0.1f));
                box.offset = (min + max) * 0.5f;
                foreach (var r in runners)
                    if (r != null && r.Collider != null) Physics2D.IgnoreCollision(box, r.Collider);

                var body = piece.AddComponent<Rigidbody2D>();
                body.gravityScale = 2.5f;
                body.linearVelocity = velocity * 0.4f + Random.insideUnitCircle * 4f + Vector2.up * 4f;
                body.angularVelocity = Random.Range(-720f, 720f);

                Destroy(piece, 4f);
                lr.enabled = false;
            }
        }
    }
}
