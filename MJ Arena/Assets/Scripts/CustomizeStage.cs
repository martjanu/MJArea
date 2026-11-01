using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// The customize screen's preview: your stickman in your outfit, really running along an endless flat
    /// floor far below the track (so the trail looks exactly as in a race), with the main camera following it.
    /// </summary>
    public class CustomizeStage : MonoBehaviour
    {
        const float Speed = 8f, FloorY = -0.96f, TickGap = 2f;
        const int TickCount = 26;
        static readonly Vector3 Origin = new Vector3(0f, -1000f, 0f);

        /// <summary>Show a shield bubble in your SHIELD style (on the EFFECTS tab).</summary>
        public bool ShowShield;

        /// <summary>OBSTACLES tab: a mystery box and a few obstacles in your styles roll by, the floor in your theme.</summary>
        public bool ShowTrack
        {
            get { return showTrack; }
            set { if (value != showTrack) { showTrack = value; RefreshTrack(); } }
        }
        bool showTrack;
        float nextTrack = -1f;
        const float TrackEvery = 2.6f;

        Transform man;
        StickmanVisual visual;
        LineRenderer floor;
        readonly LineRenderer[] ticks = new LineRenderer[TickCount];
        readonly LineRenderer[] rings = new LineRenderer[1];

        // the effect being shown (EFFECTS tab), replayed every few seconds
        CosmeticSlot demo = CosmeticSlot.Shield;
        float nextDemo = -1f, frozenUntil = -1f;
        FreezeProp freeze;
        GameObject soapShown;
        const float DemoEvery = 3.2f, FreezeSeconds = 2.4f;

        CameraFollow follow;
        Camera cam;
        Transform oldTarget;
        float oldX, oldY, oldSize;

        static CustomizeStage instance;

        /// <summary>Starts the preview and points the camera at it.</summary>
        public static CustomizeStage Begin(CameraFollow follow)
        {
            if (instance == null) instance = new GameObject("CustomizeStage").AddComponent<CustomizeStage>();
            instance.gameObject.SetActive(true);
            instance.Take(follow);
            return instance;
        }

        void Awake()
        {
            var go = new GameObject("PreviewRunner");
            go.transform.SetParent(transform, false);
            man = go.transform;
            visual = go.AddComponent<StickmanVisual>();
            go.AddComponent<StickmanOutfit>().useMine = true;
            var floorColor = NeonDraw.Hdr(new Color(0.55f, 0.35f, 1f), 1.8f);
            floor = NeonDraw.Line(transform, "Floor", floorColor, 0.06f, false, new Vector3[2], 5);
            var tickColor = NeonDraw.Hdr(new Color(0.55f, 0.35f, 1f), 0.9f, 0.6f);
            for (int i = 0; i < TickCount; i++) ticks[i] = NeonDraw.Line(transform, "Tick", tickColor, 0.04f, false, new Vector3[2], 4);
        }

        void Take(CameraFollow f)
        {
            follow = f;
            man.position = Origin;
            if (follow == null) return;
            cam = follow.GetComponent<Camera>();
            oldTarget = follow.target; oldX = follow.xOffset; oldY = follow.yOffset;
            oldSize = cam != null ? cam.orthographicSize : 0f;
            follow.target = man;
            follow.xOffset = 2.7f;   // the runner sits left, the menu card on the right
            follow.yOffset = 0.5f;
            if (cam != null) cam.orthographicSize = 2.4f;   // close up, so the outfit reads
            follow.Snap();
        }

        static readonly CosmeticSlot[] Shown = { CosmeticSlot.Lightning, CosmeticSlot.Soap, CosmeticSlot.Freeze, CosmeticSlot.Teleport };
        bool cycling;
        int cycleIndex;

        /// <summary>Shows a box effect in your style on the preview runner now, and every few seconds after.</summary>
        public void Demo(CosmeticSlot slot)
        {
            if (System.Array.IndexOf(Shown, slot) < 0) return;   // the shield is always on show
            StopFreeze(false);
            cycling = false;
            demo = slot;
            nextDemo = 0f;
        }

        /// <summary>The EFFECTS tab just opened: show every effect in turn until one is picked.</summary>
        public void CycleDemos()
        {
            StopFreeze(false);
            cycling = true;
            cycleIndex = 0;
            nextDemo = Time.time + 0.4f;
        }

        public void StopDemos()
        {
            StopFreeze(false);
            cycling = false;
            nextDemo = -1f;
        }

        /// <summary>Your OBSTACLES / BOXES style changed: recolour the floor and show a fresh sample now.</summary>
        public void RefreshTrack()
        {
            var t = TrackSkins.ThemeOf(showTrack ? Cosmetics.Mine[CosmeticSlot.Obstacles] : 0, null);
            floor.sharedMaterial = NeonDraw.GetMaterial(NeonDraw.Hdr(t.ground, 1.8f));
            var tick = NeonDraw.GetMaterial(NeonDraw.Hdr(t.ground, 0.9f, 0.6f));
            foreach (var lr in ticks) lr.sharedMaterial = tick;
            nextTrack = showTrack ? 0f : -1f;
        }

        /// <summary>A floating box, a strip of spikes and a moving block a few metres ahead (gone once passed).</summary>
        void SpawnTrackSample()
        {
            var t = TrackSkins.ThemeOf(Cosmetics.Mine[CosmeticSlot.Obstacles], null);
            var go = new GameObject("TrackSample");
            go.transform.SetParent(transform, false);
            float x = man.position.x + 4f, y = Origin.y + FloorY;
            go.transform.position = new Vector3(x, y, 0f);
            var box = new GameObject("Box").transform;
            box.SetParent(go.transform, false);
            box.localPosition = new Vector3(0f, 2.1f, 0f);
            TrackSkins.DrawBox(box, Cosmetics.Mine[CosmeticSlot.Boxes], t.fill, 0.08f);
            bool flames = Cosmetics.IsDarkMage(CosmeticSlot.Obstacles, Cosmetics.Mine[CosmeticSlot.Obstacles]);
            var spikes = flames ? null : new Vector3[9];
            if (flames)
            {
                // the same flame spikes the DARK MAGE track uses
                var shape = LevelGenerator.SpikePoints(4, 0.6f, 0.7f, true);
                spikes = new Vector3[shape.Length];
                for (int i = 0; i < shape.Length; i++) spikes[i] = shape[i] + new Vector3(2.2f, 0f, 0f);
            }
            else for (int i = 0; i < spikes.Length; i++) spikes[i] = new Vector3(2.2f + i * 0.3f, i % 2 == 1 ? 0.7f : 0f, 0f);
            if (Cosmetics.IsSpartan(CosmeticSlot.Obstacles, Cosmetics.Mine[CosmeticSlot.Obstacles]))
            {
                // the same little spear-holding soldiers the SPARTAN track uses
                var row = new GameObject("Soldiers").transform;
                row.SetParent(go.transform, false);
                row.localPosition = new Vector3(2.2f, 0f, 0f);
                LevelGenerator.DrawSoldiers(row, 4, 0.6f, 0.7f, 1f, 0.08f, 2.6f);
            }
            else NeonDraw.Line(go.transform, "Spikes", NeonDraw.Hdr(t.hazard, 2.6f), 0.08f, false, spikes, 6);
            NeonDraw.Fill(go.transform, "BlockFill", new Vector2(5.6f, 0.9f), new Vector2(1.2f, 0.5f), t.fill, 4);
            NeonDraw.Line(go.transform, "Block", NeonDraw.Hdr(t.moving, 1.8f), 0.08f, true, NeonDraw.RectPoints(new Vector2(5.6f, 0.9f), new Vector2(1.2f, 0.5f)), 5);
            NeonDraw.Line(go.transform, "Pad", NeonDraw.Hdr(t.pad, 2.4f), 0.08f, false, new[] { new Vector3(-1.6f, 0.05f), new Vector3(-0.8f, 0.05f) }, 6);
            NeonDraw.Line(go.transform, "Orb", NeonDraw.Hdr(t.orb, 2.4f), 0.06f, true, NeonDraw.CirclePoints(new Vector2(8f, 2.2f), 0.35f, 16), 6);
            Destroy(go, 3.5f);
        }

        void PlayDemo()
        {
            int style = Cosmetics.Mine[demo];
            switch (demo)
            {
                case CosmeticSlot.Lightning:
                    LightningFx.Strike(man.position, style);
                    break;
                case CosmeticSlot.Soap:
                {
                    // lying on the floor just ahead, so you see it as you run past
                    if (soapShown != null) Destroy(soapShown);
                    soapShown = new GameObject("SoapShown");
                    soapShown.transform.SetParent(transform, false);
                    soapShown.transform.position = new Vector3(man.position.x + 3f, Origin.y + FloorY, 0f);
                    var body = new GameObject("Body").transform;
                    body.SetParent(soapShown.transform, false);
                    body.localScale = new Vector3(1.5f, 1.5f, 1f);
                    EffectSkins.DrawSoap(body, style, null);
                    Destroy(soapShown, 2.5f);
                    break;
                }
                case CosmeticSlot.Freeze:
                    freeze = EffectSkins.MakeFreeze(man, style, 1f, 15, 23);
                    visual.Frozen = EffectSkins.PoseFor(style);
                    frozenUntil = Time.time + FreezeSeconds;
                    break;
                case CosmeticSlot.Teleport:
                {
                    Vector3 from = man.position;
                    man.position += Vector3.right * 6f;
                    TeleportFx.Play(from, man.position, style);
                    if (follow != null) follow.Snap();
                    break;
                }
            }
        }

        void StopFreeze(bool burst)
        {
            if (freeze != null)
            {
                if (burst) freeze.Burst(null);
                Destroy(freeze.gameObject);
                freeze = null;
            }
            visual.Frozen = StickmanVisual.FrozenPose.None;
            frozenUntil = -1f;
        }

        /// <summary>Gives the camera back to the game and hides the preview.</summary>
        public void End()
        {
            StopDemos();
            ShowTrack = false;
            if (follow != null)
            {
                follow.target = oldTarget; follow.xOffset = oldX; follow.yOffset = oldY;
                if (cam != null) cam.orthographicSize = oldSize;
                follow.Snap();
            }
            follow = null;
            gameObject.SetActive(false);
        }

        void Update()
        {
            bool stuck = freeze != null;
            if (!stuck) man.position += Vector3.right * Speed * Time.deltaTime;
            visual.SetState(true, stuck ? 0f : Speed, true);
            if (stuck)
            {
                float left = frozenUntil - Time.time;
                if (left < 0.8f) freeze.Crack(1f, 24);
                if (left <= 0f) StopFreeze(true);
            }
            if (nextTrack >= 0f && Time.time >= nextTrack)
            {
                nextTrack = Time.time + TrackEvery;
                SpawnTrackSample();
            }
            if (nextDemo >= 0f && Time.time >= nextDemo)
            {
                nextDemo = Time.time + DemoEvery;
                if (cycling) { demo = Shown[cycleIndex]; cycleIndex = (cycleIndex + 1) % Shown.Length; }
                PlayDemo();
            }

            // an endless floor: one long line under the camera, ticks fixed to the world so they scroll by
            float x = man.position.x, y = Origin.y + FloorY;
            floor.SetPosition(0, new Vector3(x - 30f, y, 0f));
            floor.SetPosition(1, new Vector3(x + 30f, y, 0f));
            float first = Mathf.Floor((x - 20f) / TickGap) * TickGap;
            for (int i = 0; i < TickCount; i++)
            {
                float tx = first + i * TickGap;
                ticks[i].SetPosition(0, new Vector3(tx, y - 0.05f, 0f));
                ticks[i].SetPosition(1, new Vector3(tx - 0.35f, y - 0.45f, 0f));
            }

            RunnerController.ShowShieldRings(man, rings, ShowShield ? 1 : 0, Cosmetics.Mine[CosmeticSlot.Shield]);
        }
    }
}
