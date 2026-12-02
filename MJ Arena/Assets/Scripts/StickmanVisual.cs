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

        public const float HipY = -0.1f, NeckY = 0.42f, HeadR = 0.2f;
        public const float Thigh = 0.42f, Shin = 0.42f, UpperArm = 0.3f, Forearm = 0.28f;

        /// <summary>Where the joints are right now (local space), for the outfit drawn on top.</summary>
        public StickPose Pose { get { return pose; } }
        StickPose pose;
        /// <summary>Broken apart (crash): the outfit hides too.</summary>
        public bool IsShattered { get { return shattered; } }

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

        /// <summary>How far this stickman is drawn behind (negative) others; the outfit follows it.</summary>
        public int SortingOffset { get; private set; }

        /// <summary>Draw this stickman behind (negative) or in front of (positive) others.</summary>
        public void SetSortingOffset(int offset)
        {
            SortingOffset = offset;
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

        /// <summary>DARK MAGE GO: blows the countdown flames away - leans in, arms thrust forward for a moment.</summary>
        public void Blow(float seconds) { blowStart = Time.time; blowSeconds = seconds; }
        float blowStart = -10f, blowSeconds = 0.7f;
        float BlowAmount
        {
            get
            {
                float t = (Time.time - blowStart) / blowSeconds;
                if (t < 0f || t > 1f) return 0f;
                return t < 0.2f ? t / 0.2f : (t > 0.75f ? (1f - t) / 0.25f : 1f);   // quick thrust, hold, ease back
            }
        }

        /// <summary>Running speed right now (m/s), as last set.</summary>
        public float Speed { get { return speed; } }

        public void SetState(bool isGrounded, float currentSpeed, bool isRunning)
        {
            grounded = isGrounded;
            speed = currentSpeed;
            running = isRunning;
        }

        /// <summary>Victory dance (after crossing the finish line).</summary>
        public bool Dancing { get; set; }

        /// <summary>Swinging on a castle chandelier: both arms straight up, legs dangling.</summary>
        public bool Hanging { get; set; }

        /// <summary>GALAXY RUN: standing on a hoverboard (Riding) or lying flat on it holding on (Prone: the SPEED BOOST).</summary>
        public enum BoardPose { None, Riding, Prone }
        public BoardPose Board
        {
            get { return board; }
            set
            {
                if (value == board) return;
                board = value;
                if (board == BoardPose.None) { if (hoverBoard != null) { Destroy(hoverBoard.gameObject); hoverBoard = null; } }
                else if (hoverBoard == null) hoverBoard = HoverBoard.Make(transform, BoardY, 20 + SortingOffset);
            }
        }
        BoardPose board;
        HoverBoard hoverBoard;
        /// <summary>The board's deck, under the feet.</summary>
        public const float BoardY = HipY - Thigh - Shin - 0.06f;

        /// <summary>How a frozen stickman holds still in some FREEZE styles (typing at a desk, asleep...).</summary>
        public enum FrozenPose { None, Typing, Sleeping, Hero, Phone, Lotus, Crouch }
        public FrozenPose Frozen { get; set; }

        /// <summary>Legs not drawn (a robe down to the ground covers them).</summary>
        public bool HideLegs { get; set; }

        /// <summary>DARK MAGE gloves: the front arm stays bent, holding the spell book to the chest.</summary>
        public bool HoldBook { get; set; }

        /// <summary>Struck by lightning (shaking with electricity), slipped on soap (falls on its back and gets
        /// up), or jolted by a strike nearby (a few sparks). Set every frame by the runner, or by the network
        /// for another player's ghost.</summary>
        public StunKind Stun
        {
            get { return stun; }
            set
            {
                if (value == stun) return;
                stun = value;
                stunAge = 0f;
                if (slipProp != null)
                {
                    if (slipProp.name == "Frog") EffectSkins.FrogPuff(transform.position);   // turns back into a stickman
                    Destroy(slipProp.gameObject); slipProp = null;
                }
                if (stun == StunKind.Cursed || stun == StunKind.Surfed) slipProp = EffectSkins.SlipProp(transform, stun, 20 + SortingOffset);
            }
        }
        StunKind stun;
        float stunAge;
        Transform slipProp;   // the swirling pages / the shield sled of a unique set's soap
        LineRenderer sparks;
        readonly Vector3[] sparkPts = new Vector3[9];
        static readonly Color SparkColor = new Color(1f, 0.95f, 0.45f);

        /// <summary>Not drawn at all (your runner waiting behind the menus before a game starts).</summary>
        public bool Hidden { get; set; }
        bool hiddenNow;

        void LateUpdate()
        {
            if (shattered) return;
            if (Hidden != hiddenNow)
            {
                hiddenNow = Hidden;
                foreach (var lr in new[] { head, torso, armL, armR }) lr.enabled = !Hidden;
                legL.enabled = legR.enabled = !Hidden && !HideLegs;
                if (sparks != null) sparks.enabled = false;
            }
            if (Hidden) return;
            if (torso.enabled && legL.enabled == HideLegs) { legL.enabled = !HideLegs; legR.enabled = !HideLegs; }
            UpdatePose(Time.deltaTime);
        }

        void UpdatePose(float dt)
        {
            stunAge += dt;
            UpdateSparks();
            if (stun == StunKind.Cursed) { FrogPose(); return; }
            ShowBody(true);
            if (stun == StunKind.Slipped) { SlipPose(); return; }
            if (stun == StunKind.Surfed) { SurfPose(); return; }
            if (board != BoardPose.None && !Dancing) { BoardPoseNow(); return; }
            if (Frozen != FrozenPose.None && stun != StunKind.Zapped) { FrozenPoseNow(); return; }

            float lean = running ? Mathf.Clamp(speed * 0.014f, 0f, 0.2f) : 0f;
            float blow = BlowAmount;
            lean = Mathf.Lerp(lean, 0.3f, blow);   // leans into the blow
            Vector2 hip = new Vector2(0f, HipY);
            Vector2 neck = new Vector2(lean, NeckY);
            if (stun == StunKind.Zapped)
            {
                // shaking with electricity: the body jitters every frame, arms and legs stiff and spread
                Vector2 j = Random.insideUnitCircle * 0.06f;
                hip += j;
                neck += j + Random.insideUnitCircle * 0.05f;
            }
            Vector2 shoulder = Vector2.Lerp(hip, neck, 0.9f);
            Vector2 headCenter = neck + new Vector2(lean * 0.4f, HeadR + 0.03f);

            torso.SetPosition(0, hip);
            torso.SetPosition(1, neck);
            head.SetPositions(NeonDraw.CirclePoints(headCenter, HeadR, headPts));
            pose.hip = hip; pose.neck = neck; pose.shoulder = shoulder; pose.head = headCenter;

            float tB, kB, tF, kF, aB, eB, aF, eF;
            if (stun == StunKind.Zapped)
            {
                float r = 0.25f;
                tF = 0.35f + Random.Range(-r, r); kF = 0.1f;
                tB = -0.35f + Random.Range(-r, r); kB = 0.1f;
                aF = 2.2f + Random.Range(-r, r); eF = 0.3f + Random.Range(-r, r);
                aB = -2.2f + Random.Range(-r, r); eB = -0.3f + Random.Range(-r, r);
            }
            else if (Hanging)
            {
                phase += dt * 6f;
                float s = Mathf.Sin(phase);
                tF = 0.25f + s * 0.15f; kF = 0.5f; tB = -0.1f - s * 0.15f; kB = 0.7f;
                aF = 2.95f; eF = 0.05f; aB = -2.95f; eB = -0.05f;
            }
            else if (Dancing)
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

            if (HoldBook && !Dancing && stun != StunKind.Zapped)
            {
                aF = 0.55f; eF = 2.3f;   // forearm folded up across the chest
            }
            if (blow > 0f)
            {
                // both arms thrust forward, palms out: pushing the gust away
                aF = Mathf.Lerp(aF, 1.75f, blow); eF = Mathf.Lerp(eF, 0.1f, blow);
                aB = Mathf.Lerp(aB, 1.55f, blow); eB = Mathf.Lerp(eB, 0.2f, blow);
            }
            SetLimb(legR, hip, tF, Thigh, tF - kF, Shin, out pose.kneeF, out pose.footF);
            SetLimb(legL, hip, tB, Thigh, tB - kB, Shin, out pose.kneeB, out pose.footB);
            SetLimb(armR, shoulder, aF, UpperArm, aF + eF, Forearm, out pose.elbowF, out pose.handF);
            SetLimb(armL, shoulder, aB, UpperArm, aB + eB, Forearm, out pose.elbowB, out pose.handB);
        }

        /// <summary>Holding still inside a FREEZE prop: sitting at a desk typing, lying asleep, a statue's pose, on the phone.</summary>
        void FrozenPoseNow()
        {
            Vector2 hip, neck;
            float tF, kF, tB, kB, aF, eF, aB, eB;
            if (Frozen == FrozenPose.Crouch)
            {
                // crouched low, both arms up holding the shield overhead
                hip = new Vector2(-0.05f, -0.5f); neck = new Vector2(0.12f, -0.02f);
                tF = 1.5f; kF = 2.4f; tB = 0.6f; kB = 2.2f;
                aF = 2.3f; eF = 0.3f; aB = 2.1f; eB = 0.4f;
            }
            else if (Frozen == FrozenPose.Lotus)
            {
                // floating cross-legged, hands resting on the knees
                float bob = Mathf.Sin(Time.time * 2.5f) * 0.06f;
                hip = new Vector2(0f, -0.12f + bob); neck = new Vector2(0f, 0.42f + bob);   // well off the ground
                tF = 1.35f; kF = 2.7f; tB = 1.15f; kB = 2.5f;
                aF = 0.55f; eF = 1.0f; aB = 0.45f; eB = 1.1f;
            }
            else if (Frozen == FrozenPose.Sleeping)
            {
                // flat on the ground, head forward, legs back
                hip = new Vector2(-0.25f, -0.84f); neck = new Vector2(0.27f, -0.84f);
                tF = -1.55f; kF = 0f; tB = -1.5f; kB = -0.1f;
                aF = -1.4f; eF = 0f; aB = -1.3f; eB = 0f;
            }
            else if (Frozen == FrozenPose.Typing)
            {
                // on a chair, thighs level, fingers on the keyboard
                hip = new Vector2(0f, -0.47f); neck = new Vector2(0.06f, 0.05f);
                tF = 1.57f; kF = 1.57f; tB = 1.5f; kB = 1.5f;
                float tap = Mathf.Sin(Time.time * 24f) * 0.12f;
                aF = 0.9f + tap; eF = 0.65f; aB = 0.8f - tap; eB = 0.75f;
            }
            else if (Frozen == FrozenPose.Phone)
            {
                hip = new Vector2(0f, HipY); neck = new Vector2(0f, NeckY);
                tF = 0.12f; kF = 0f; tB = -0.12f; kB = 0f;
                aF = 2.4f; eF = -4.3f; aB = -0.15f; eB = 0.2f;
            }
            else
            {
                // STATUE: one fist raised high
                hip = new Vector2(0f, HipY); neck = new Vector2(0f, NeckY);
                tF = 0.3f; kF = 0f; tB = -0.2f; kB = 0f;
                aF = 2.9f; eF = 0f; aB = -0.4f; eB = 0.3f;
            }
            Vector2 shoulder = Vector2.Lerp(hip, neck, 0.9f);
            Vector2 headCenter = neck + (neck - hip).normalized * (HeadR + 0.03f);
            torso.SetPosition(0, hip);
            torso.SetPosition(1, neck);
            head.SetPositions(NeonDraw.CirclePoints(headCenter, HeadR, headPts));
            pose.hip = hip; pose.neck = neck; pose.shoulder = shoulder; pose.head = headCenter;
            SetLimb(legR, hip, tF, Thigh, tF - kF, Shin, out pose.kneeF, out pose.footF);
            SetLimb(legL, hip, tB, Thigh, tB - kB, Shin, out pose.kneeB, out pose.footB);
            SetLimb(armR, shoulder, aF, UpperArm, aF + eF, Forearm, out pose.elbowF, out pose.handF);
            SetLimb(armL, shoulder, aB, UpperArm, aB + eB, Forearm, out pose.elbowB, out pose.handB);
        }

        /// <summary>Slipped on soap: feet fly forward, it lands on its back, then scrambles up (one second).</summary>
        void SlipPose()
        {
            float t = Mathf.Clamp01(stunAge / BoxEffects.StunSeconds);
            // 0..0.25 s: feet whip out, 0.25..0.75 s: flat on its back, then gets up
            float down = t < 0.25f ? t / 0.25f : (t < 0.75f ? 1f : 1f - (t - 0.75f) / 0.25f);
            down = Mathf.SmoothStep(0f, 1f, down);
            float drop = 0.45f * down;
            Vector2 hip = new Vector2(0.05f * down, HipY - drop);
            Vector2 neck = Vector2.Lerp(new Vector2(0.05f, NeckY), new Vector2(-0.45f, HipY - drop + 0.18f), down);
            Vector2 shoulder = Vector2.Lerp(hip, neck, 0.9f);
            Vector2 dirUp = (neck - hip).normalized;
            Vector2 headCenter = neck + dirUp * (HeadR + 0.03f);
            torso.SetPosition(0, hip);
            torso.SetPosition(1, neck);
            head.SetPositions(NeonDraw.CirclePoints(headCenter, HeadR, headPts));
            pose.hip = hip; pose.neck = neck; pose.shoulder = shoulder; pose.head = headCenter;
            float flail = Mathf.Sin(stunAge * 30f) * 0.4f * down;
            // legs kicked up in front, arms thrown up and waving
            SetLimb(legR, hip, Mathf.Lerp(0.2f, 1.9f, down), Thigh, Mathf.Lerp(0f, 1.6f, down), Shin, out pose.kneeF, out pose.footF);
            SetLimb(legL, hip, Mathf.Lerp(-0.2f, 1.5f, down), Thigh, Mathf.Lerp(-0.1f, 1.3f, down), Shin, out pose.kneeB, out pose.footB);
            SetLimb(armR, shoulder, Mathf.Lerp(0.3f, 2.6f, down) + flail, UpperArm, Mathf.Lerp(0.5f, 3.0f, down) + flail, Forearm, out pose.elbowF, out pose.handF);
            SetLimb(armL, shoulder, Mathf.Lerp(-0.3f, 2.0f, down) - flail, UpperArm, Mathf.Lerp(-0.1f, 2.6f, down) - flail, Forearm, out pose.elbowB, out pose.handB);
        }

        /// <summary>DARK MAGE soap: turned into a neon frog for the second - the stickman (and its outfit) is
        /// hidden, the frog (`slipProp`) sits where it stood, hops once, croaks, and it turns back.</summary>
        public bool IsFrog { get { return stun == StunKind.Cursed && !shattered; } }

        const float FrogSize = 1.6f;   // big enough to read as a frog at race zoom

        void FrogPose()
        {
            ShowBody(false);
            if (slipProp == null) return;
            float t = Mathf.Clamp01(stunAge / BoxEffects.StunSeconds);
            float hop = t > 0.3f && t < 0.65f ? Mathf.Sin((t - 0.3f) / 0.35f * Mathf.PI) : 0f;
            float squash = t > 0.22f && t < 0.3f ? 1f - (t - 0.22f) / 0.08f * 0.25f : 1f;   // crouches before the hop
            slipProp.localPosition = new Vector3(hop * 0.15f, HipY - Thigh - Shin + hop * 0.6f, 0f);
            slipProp.localScale = new Vector3(2f - squash, squash, 1f) * FrogSize;
            slipProp.localRotation = Quaternion.Euler(0f, 0f, hop > 0f ? (t < 0.475f ? 12f : -10f) * hop : 0f);
        }

        void ShowBody(bool on)
        {
            if (torso.enabled == on) return;
            foreach (var lr in new[] { head, torso, armL, armR }) lr.enabled = on;
            legL.enabled = legR.enabled = on && !HideLegs;
        }

        /// <summary>SPARTAN soap: hops onto the shield and rides it like a sled - crouched, arms flailing, the
        /// shield spinning under the feet, sparks behind; at the end the shield flies off and he steps down.</summary>
        void SurfPose()
        {
            float t = Mathf.Clamp01(stunAge / BoxEffects.StunSeconds);
            float lift, slide, crouch;
            if (t < 0.15f) { float u = t / 0.15f; lift = Mathf.Sin(u * Mathf.PI) * 0.3f + 0.1f * u; slide = 0f; crouch = u; }
            else if (t < 0.8f) { float u = (t - 0.15f) / 0.65f; lift = 0.1f; slide = 0.7f * u; crouch = 1f; }
            else
            {
                // steps off backwards as the shield shoots on, and stands again
                float u = Mathf.SmoothStep(0f, 1f, (t - 0.8f) / 0.2f);
                lift = Mathf.Lerp(0.1f, 0f, u) + Mathf.Sin(u * Mathf.PI) * 0.15f; slide = Mathf.Lerp(0.7f, 0f, u); crouch = 1f - u;
            }
            float flail = Mathf.Sin(stunAge * 22f) * 0.6f * crouch, wob = Mathf.Sin(stunAge * 14f) * 0.2f * crouch;
            var hip = new Vector2(0f, HipY - 0.22f * crouch);
            var p = StickPose.Make(hip, hip + new Vector2(0.1f * crouch + wob * 0.2f, 0.52f),
                Mathf.Lerp(0.2f, 0.7f, crouch), Mathf.Lerp(0f, 1.3f, crouch), Mathf.Lerp(-0.2f, -0.3f, crouch), Mathf.Lerp(0f, 0.7f, crouch),
                Mathf.Lerp(0.3f, 2.2f, crouch) + flail, 0.4f + flail * 0.5f, Mathf.Lerp(-0.3f, -2.2f, crouch) - flail, -0.4f - flail * 0.5f);
            ApplyPose(Moved(p, 0f, new Vector2(slide, lift)));
            if (slipProp != null)
            {
                // the sled: under the feet while riding, spinning; then it flies off on its own and fades
                float x = t < 0.8f ? slide : 0.7f + (t - 0.8f) * 9f;
                float y = HipY - Thigh - Shin + (t < 0.15f ? 0f : 0.02f) + (t >= 0.8f ? (t - 0.8f) * 2f : 0f);
                slipProp.localPosition = new Vector3(x, y, 0f);
                slipProp.gameObject.SetActive(t >= 0.12f);
                if (slipProp.childCount > 0) slipProp.GetChild(0).localScale = new Vector3(1.5f * Mathf.Cos(stunAge * 16f), 1.5f, 1f);
                if (t >= 0.8f) slipProp.localScale = Vector3.one * Mathf.Clamp01(1f - (t - 0.8f) / 0.2f);
            }
        }

        float boardAge;
        void BoardPoseNow()
        {
            boardAge += Time.deltaTime;
            float bob = Mathf.Sin(boardAge * 5f) * 0.025f;
            if (hoverBoard != null) hoverBoard.Prone = board == BoardPose.Prone;
            StickPose p;
            if (board == BoardPose.Prone)
            {
                // flat on the deck, head forward, hands gripping the nose, legs trailing
                var hip = new Vector2(-0.38f, BoardY + 0.16f + bob);
                var neck = new Vector2(0.22f, BoardY + 0.22f + bob);
                p = StickPose.Make(hip, neck, -1.48f, 0.05f, -1.62f, 0.1f, 0.55f, 0.35f, 0.35f, 0.25f);
            }
            else
            {
                // a surfer's stance: knees bent, feet apart on the deck, arms out for balance (a little sway)
                float sway = Mathf.Sin(boardAge * 2.3f) * 0.12f;
                var hip = new Vector2(0f, HipY - 0.17f + bob);
                var neck = hip + new Vector2(0.1f, 0.5f);
                p = StickPose.Make(hip, neck, 0.6f, 0.95f, -0.55f, -0.45f, 1.55f + sway, 0.3f, -1.65f + sway, -0.3f);
            }
            ApplyPose(p);
        }

        /// <summary>A pose turned around its hips (degrees, positive = backwards) and moved.</summary>
        static StickPose Moved(StickPose p, float degrees, Vector2 offset)
        {
            var pivot = p.hip;
            var rot = Quaternion.Euler(0f, 0f, degrees);
            System.Func<Vector2, Vector2> M = v => pivot + (Vector2)(rot * (v - pivot)) + offset;
            p.hip = M(p.hip); p.neck = M(p.neck); p.shoulder = M(p.shoulder); p.head = M(p.head);
            p.kneeF = M(p.kneeF); p.footF = M(p.footF); p.kneeB = M(p.kneeB); p.footB = M(p.footB);
            p.elbowF = M(p.elbowF); p.handF = M(p.handF); p.elbowB = M(p.elbowB); p.handB = M(p.handB);
            return p;
        }

        void ApplyPose(StickPose p)
        {
            pose = p;
            torso.SetPosition(0, p.hip);
            torso.SetPosition(1, p.neck);
            head.SetPositions(NeonDraw.CirclePoints(p.head, HeadR, headPts));
            legR.SetPosition(0, p.hip); legR.SetPosition(1, p.kneeF); legR.SetPosition(2, p.footF);
            legL.SetPosition(0, p.hip); legL.SetPosition(1, p.kneeB); legL.SetPosition(2, p.footB);
            armR.SetPosition(0, p.shoulder); armR.SetPosition(1, p.elbowF); armR.SetPosition(2, p.handF);
            armL.SetPosition(0, p.shoulder); armL.SetPosition(1, p.elbowB); armL.SetPosition(2, p.handB);
        }

        /// <summary>The LIGHTNING style of the strike that shocked it: the shock takes that look.</summary>
        public int ShockStyle { get; set; }
        Color shockColor = SparkColor;
        const float ShockGlow = 2f;   // bright, but not so much the bloom swallows the stickman
        int shockColorFor = -1;
        StunKind shockColorStun;
        readonly LineRenderer[] stars = new LineRenderer[3];
        ParticleSystem shockFlames;

        /// <summary>The spark colour for a lightning style (RAINBOW: a new colour for every strike).</summary>
        void PickShockColor()
        {
            if (shockColorFor == ShockStyle && shockColorStun == stun) return;
            shockColorFor = ShockStyle;
            shockColorStun = stun;
            if (Cosmetics.IsSpartan(CosmeticSlot.Lightning, ShockStyle)) shockColor = Cosmetics.HotGold;
            else if (ShockStyle == 0) shockColor = SparkColor;
            else if (ShockStyle == 6) shockColor = Color.HSVToRGB(Random.value, 0.8f, 1f);   // RAINBOW
            else if (ShockStyle == 9) shockColor = Color.white;                             // MEGA BOLT
            else shockColor = Cosmetics.ColorOf(CosmeticSlot.Lightning, ShockStyle);
            if (sparks != null) sparks.sharedMaterial = NeonDraw.GetMaterial(NeonDraw.Hdr(shockColor, ShockGlow));
        }

        /// <summary>
        /// The shock in the caster's LIGHTNING style: crackling arcs in its colour (lots when struck, a few when
        /// jolted), stars circling the head for HAMMER / ANVIL (and SPARTAN, after the spear), small blue flames
        /// licking round the body for DARK MAGE.
        /// </summary>
        void UpdateSparks()
        {
            bool struck = stun == StunKind.Zapped, jolted = stun == StunKind.Jolted;
            if (struck || jolted) PickShockColor();
            bool dark = Cosmetics.IsDarkMage(CosmeticSlot.Lightning, ShockStyle);
            bool hammer = ShockStyle == 7 || ShockStyle == 8;
            bool sparta = Cosmetics.IsSpartan(CosmeticSlot.Lightning, ShockStyle);
            UpdateStars((struck || jolted) && (hammer || sparta), struck);
            UpdateShockFlames((struck || jolted) && dark, struck);
            bool on = !dark && !hammer && (struck || (jolted && Mathf.Repeat(stunAge * 7f, 1f) < 0.5f));
            if (on && sparks == null)
            {
                sparks = NeonDraw.Line(transform, "Sparks", NeonDraw.Hdr(shockColor, ShockGlow), 0.04f, false, sparkPts, 24);
                sparks.useWorldSpace = false;
            }
            if (sparks == null) return;
            if (sparks.enabled != on) sparks.enabled = on;
            if (!on) return;
            // a zig-zag that wanders around the stickman, redrawn every frame
            float a = Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < sparkPts.Length; i++)
            {
                a += Random.Range(0.3f, 0.9f);
                float rad = Random.Range(0.35f, stun == StunKind.Zapped ? 0.75f : 0.55f);
                sparkPts[i] = new Vector3(Mathf.Cos(a) * rad * 0.8f, 0.2f + Mathf.Sin(a) * rad, 0f);
            }
            sparks.widthMultiplier = stun == StunKind.Zapped ? 0.045f : 0.03f;   // thin arcs (a width of 1 drew a metre-wide glowing blob)
            sparks.SetPositions(sparkPts);
        }

        /// <summary>Little stars circling the head, as if hit on it (three when struck, two smaller when jolted).</summary>
        void UpdateStars(bool on, bool big)
        {
            for (int i = 0; i < stars.Length; i++)
            {
                bool show = on && (big || i < 2);
                if (show && stars[i] == null)
                {
                    stars[i] = NeonDraw.Line(transform, "Star", NeonDraw.Hdr(Color.white, 2.6f), 0.05f, true, new Vector3[8], 25);
                    stars[i].useWorldSpace = false;
                }
                if (stars[i] == null) continue;
                if (stars[i].enabled != show) stars[i].enabled = show;
                if (!show) continue;
                stars[i].sharedMaterial = NeonDraw.GetMaterial(NeonDraw.Hdr(shockColor, 2.6f));
                float a = stunAge * 6f + i * Mathf.PI * 2f / 3f;
                Vector2 c = pose.head + new Vector2(Mathf.Cos(a) * 0.38f, 0.3f + Mathf.Sin(a) * 0.1f);
                float r = big ? 0.15f : 0.1f;
                for (int k = 0; k < 8; k++)
                {
                    float ang = k * Mathf.PI / 4f + stunAge * 4f;
                    float rr = k % 2 == 0 ? r : r * 0.4f;   // a little four-pointed star
                    stars[i].SetPosition(k, new Vector3(c.x + Mathf.Cos(ang) * rr, c.y + Mathf.Sin(ang) * rr, 0f));
                }
            }
        }

        /// <summary>DARK MAGE lightning: small blue flames licking round the body (fewer when only jolted).</summary>
        void UpdateShockFlames(bool on, bool big)
        {
            if (on && shockFlames == null)
            {
                shockFlames = Particles.DarkFlames(transform, new Vector3(0f, -0.1f, 0f), 40f, new Vector3(0.6f, 1.6f, 0.01f), 1.4f, 0.6f, 22);
                var main = shockFlames.main;
                main.startColor = new ParticleSystem.MinMaxGradient(Cosmetics.DarkLight, new Color(0.7f, 0.85f, 1f));   // light edges, so they read
            }
            if (shockFlames == null) return;
            var em = shockFlames.emission;
            em.enabled = on;
            if (on) em.rateOverTime = (big ? 80f : 30f) * Particles.Density;
        }

        // Angles are measured from straight down; positive = forward (+x).
        static void SetLimb(LineRenderer lr, Vector2 root, float a1, float len1, float a2, float len2, out Vector2 mid, out Vector2 end)
        {
            StickPose.Limb(root, a1, len1, a2, len2, out mid, out end);
            lr.SetPosition(0, root);
            lr.SetPosition(1, mid);
            lr.SetPosition(2, end);
        }

        /// <summary>Breaks the stickman into flying neon pieces.</summary>
        public void Shatter(Vector2 velocity)
        {
            if (shattered) return;
            shattered = true;
            Particles.Crash(transform.position + new Vector3(0f, 0.2f, 0f), color);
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
