using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// The customize screen's preview, far below the track on an endless flat floor, with the main camera on it.
    /// CHARACTER: your stickman really runs (so the trail looks exactly as in a race).
    /// EFFECTS: a showcase - the runner stands still, the camera pulls back so a whole effect fits, and the effect
    /// replays every ~3 s (lightning from the sky down, both teleport points, the soap's throw and landing, the
    /// freeze prop, the shield, the fog rolling in).
    /// OBSTACLES: a gallery - one obstacle at a time standing still next to the runner, with its name.
    /// </summary>
    public class CustomizeStage : MonoBehaviour
    {
        const float Speed = 8f, FloorY = -0.96f, TickGap = 2f;
        const int TickCount = 26;
        static readonly Vector3 Origin = new Vector3(0f, -1000f, 0f);

        public enum Mode { Run, Showcase, Gallery }

        /// <summary>Which tab the preview is showing (see the class summary).</summary>
        public Mode Current
        {
            get { return mode; }
            set { if (value != mode) { mode = value; EnterMode(); } }
        }
        Mode mode = Mode.Run;

        /// <summary>Show a shield bubble in your SHIELD style (on the EFFECTS tab).</summary>
        public bool ShowShield;

        Transform man, spot;   // the runner, and the fixed point the camera looks at when he stands
        StickmanVisual visual;
        LineRenderer floor;
        readonly LineRenderer[] ticks = new LineRenderer[TickCount];
        readonly LineRenderer[] rings = new LineRenderer[1];

        // the effect being shown (EFFECTS tab), replayed every few seconds
        CosmeticSlot demo = CosmeticSlot.Shield;
        float nextDemo = -1f, frozenUntil = -1f;
        FreezeProp freeze;
        GameObject soapShown;
        Vector3 soapFrom, soapTo;
        float soapAge = -1f;
        bool teleportedOut;
        float fogStart = -10f;
        float shockUntil = -1f;
        const float DemoEvery = 3.2f, FreezeSeconds = 2.4f, SoapFlight = 0.75f, TeleportGap = 3f;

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
            spot = new GameObject("Spot").transform;
            spot.SetParent(transform, false);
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
            mode = Mode.Run;
            EnterMode();
        }

        /// <summary>Camera and runner for the tab: running close up, or standing with the camera pulled back.</summary>
        void EnterMode()
        {
            StopDemos();
            ClearGallery();
            if (mode != Mode.Run)
            {
                spot.position = man.position;
                teleportedOut = false;
            }
            RefreshTrack();
            if (follow == null) return;
            if (mode == Mode.Run)
            {
                follow.target = man;
                follow.xOffset = 1.8f;   // the runner in the middle of the scene (the menu card takes the right third)
                follow.yOffset = 0.5f;
                if (cam != null) cam.orthographicSize = 2.4f;   // close up, so the outfit reads
            }
            else
            {
                // the camera stays on a fixed spot (a teleport doesn't drag it along) and pulls back
                follow.target = spot;
                follow.xOffset = mode == Mode.Showcase ? 4.5f : 4f;   // the runner well left: what happens ahead stays clear of the card
                follow.yOffset = mode == Mode.Showcase ? 1.6f : 1.1f;
                if (cam != null) cam.orthographicSize = mode == Mode.Showcase ? 3.9f : 3f;
            }
            follow.Snap();
            if (mode == Mode.Gallery) ShowGallery();
        }

        // ================= EFFECTS showcase =================

        static readonly CosmeticSlot[] Shown = { CosmeticSlot.Lightning, CosmeticSlot.Soap, CosmeticSlot.Freeze, CosmeticSlot.Teleport, CosmeticSlot.Fog };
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
            fogStart = -10f;
            if (soapShown != null) Destroy(soapShown);
            soapAge = -1f;
        }

        /// <summary>EFFECTS showcase, FOG: where its edge is in the world right now (null when not shown), and how
        /// solid it is - the menu draws the fog overlay from this, as in a race.</summary>
        public Vector3? FogEdge
        {
            get
            {
                float a = Time.time - fogStart;
                if (mode != Mode.Showcase || a < 0f || a > DemoEvery - 0.1f) return null;
                float roll = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(a / 1.1f));   // rolls in from far ahead
                return spot.position + new Vector3(Mathf.Lerp(11f, 3.5f, roll), 0f, 0f);
            }
        }
        public float FogAlpha
        {
            get { float a = Time.time - fogStart; return Mathf.Clamp01(Mathf.Min(a / 0.4f, (DemoEvery - 0.1f - a) / 0.4f)); }
        }

        void PlayDemo()
        {
            int style = Cosmetics.Mine[demo];
            if (demo != CosmeticSlot.Teleport && teleportedOut)
            {
                // back on the spot after a teleport demo, so the next effect is in the middle of the scene
                teleportedOut = false;
                man.position = spot.position;
                var outfit0 = man.GetComponent<StickmanOutfit>();
                if (outfit0 != null) outfit0.ClearTrail();
            }
            switch (demo)
            {
                case CosmeticSlot.Lightning:
                    LightningFx.Strike(man.position, style);   // the camera is pulled back: the whole bolt, sky to ground
                    shockUntil = Time.time + BoxEffects.StunSeconds;   // and the shock in that style, as a struck rival gets it
                    visual.ShockStyle = style;
                    break;
                case CosmeticSlot.Soap:
                {
                    // thrown from the hand in an arc, it lands ahead and stays lying there until the next throw
                    if (soapShown != null) Destroy(soapShown);
                    soapShown = new GameObject("SoapShown");
                    soapShown.transform.SetParent(transform, false);
                    soapFrom = man.position + new Vector3(0.2f, 0.8f, 0f);
                    soapTo = new Vector3(man.position.x + 3f, Origin.y + FloorY, 0f);
                    soapShown.transform.position = soapFrom;
                    var body = new GameObject("Body").transform;
                    body.SetParent(soapShown.transform, false);
                    body.localScale = new Vector3(1.5f, 1.5f, 1f);
                    EffectSkins.DrawSoap(body, style, null);
                    soapAge = 0f;
                    break;
                }
                case CosmeticSlot.Freeze:
                    freeze = EffectSkins.MakeFreeze(man, style, 1f, 15, 23);
                    visual.Frozen = EffectSkins.PoseFor(style);
                    frozenUntil = Time.time + FreezeSeconds;
                    break;
                case CosmeticSlot.Teleport:
                {
                    // back and forth between two points, both in view
                    Vector3 from = man.position;
                    teleportedOut = !teleportedOut;
                    man.position = spot.position + (teleportedOut ? Vector3.right * TeleportGap : Vector3.zero);
                    TeleportFx.Play(from, man.position, style);
                    var outfit = man.GetComponent<StickmanOutfit>();
                    if (outfit != null) outfit.ClearTrail();
                    break;
                }
                case CosmeticSlot.Fog:
                    fogStart = Time.time;
                    break;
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
            if (visual != null) visual.Frozen = StickmanVisual.FrozenPose.None;
            frozenUntil = -1f;
        }

        // ================= OBSTACLES gallery =================

        public enum GalleryKind { Obstacles, Box, Go }
        GalleryKind galleryKind = GalleryKind.Obstacles;
        int galleryIndex;
        float nextGallery = -1f;
        GameObject galleryItem;

        static readonly string[] GalleryNames =
            { "SPIKES", "SAW", "PLATFORM", "MOVING PLATFORM", "CRUMBLE", "JUMP PAD", "ORB", "WIND", "GRAVITY GATE", "SPEED PAD", "DOOR + BUTTON", "BOX", "FINISH" };

        /// <summary>What the gallery shows: the obstacles in turn, your mystery box, or the countdown (drawn by the menu).</summary>
        public GalleryKind Gallery
        {
            get { return galleryKind; }
            set { galleryKind = value; galleryIndex = 0; if (mode == Mode.Gallery) ShowGallery(); }
        }

        /// <summary>The name under the gallery (the obstacle, or BOX / GO).</summary>
        public string GalleryTitle
        {
            get
            {
                if (galleryKind == GalleryKind.Box) return "BOX";
                if (galleryKind == GalleryKind.Go) return "GO";
                return GalleryNames[galleryIndex];
            }
        }

        /// <summary>The &lt; &gt; arrows: the next / previous obstacle (and the automatic switching waits again).</summary>
        /// <summary>Jump the gallery to one obstacle (the DOORS row shows the door).</summary>
        public void GalleryShow(string name)
        {
            int i = System.Array.IndexOf(GalleryNames, name);
            if (i < 0) return;
            galleryKind = GalleryKind.Obstacles;
            galleryIndex = i;
            if (mode == Mode.Gallery) ShowGallery();
        }

        public void GalleryStep(int dir)
        {
            if (galleryKind != GalleryKind.Obstacles) return;
            galleryIndex = (galleryIndex + dir + GalleryNames.Length) % GalleryNames.Length;
            ShowGallery();
        }

        void ClearGallery()
        {
            if (galleryItem != null) Destroy(galleryItem);
            galleryItem = null;
            nextGallery = -1f;
        }

        void ShowGallery()
        {
            ClearGallery();
            if (mode != Mode.Gallery) return;
            // no automatic switching: what you picked stays on screen (developer 2026-11-05); < > browse the obstacles
            nextGallery = -1f;
            if (galleryKind == GalleryKind.Go) return;   // the countdown is a menu text over the scene
            galleryItem = new GameObject("GalleryItem");
            galleryItem.transform.SetParent(transform, false);
            galleryItem.transform.position = new Vector3(spot.position.x + 2.2f, Origin.y + FloorY, 0f);
            if (galleryKind == GalleryKind.Box) DrawBoxItem(galleryItem.transform);
            else DrawObstacle(galleryItem.transform, galleryIndex);
        }

        /// <summary>Your OBSTACLES / BOXES style changed: recolour the floor and redraw what is shown.</summary>
        public void RefreshTrack()
        {
            var t = TrackSkins.ThemeOf(mode == Mode.Gallery ? Cosmetics.Mine[CosmeticSlot.Obstacles] : 0, null);
            floor.sharedMaterial = NeonDraw.GetMaterial(NeonDraw.Hdr(t.ground, 1.8f));
            var tick = NeonDraw.GetMaterial(NeonDraw.Hdr(t.ground, 0.9f, 0.6f));
            foreach (var lr in ticks) lr.sharedMaterial = tick;
            if (mode == Mode.Gallery && galleryItem != null)
            {
                int keep = galleryIndex;
                float next = nextGallery;
                ShowGallery();
                galleryIndex = keep;
                nextGallery = next;
            }
        }

        void DrawBoxItem(Transform root)
        {
            var t = TrackSkins.ThemeOf(Cosmetics.Mine[CosmeticSlot.Obstacles], null);
            var box = new GameObject("Box").transform;
            box.SetParent(root, false);
            box.localPosition = new Vector3(0f, 1.6f, 0f);
            box.localScale = Vector3.one * 1.4f;
            TrackSkins.DrawBox(box, Cosmetics.Mine[CosmeticSlot.Boxes], t.fill, 0.08f);
        }

        /// <summary>One obstacle in your theme, drawn to look like the track's (no colliders: it's only a picture).</summary>
        void DrawObstacle(Transform root, int index)
        {
            int themeStyle = Cosmetics.Mine[CosmeticSlot.Obstacles];
            var t = TrackSkins.ThemeOf(themeStyle, null);
            bool dark = Cosmetics.IsDarkMage(CosmeticSlot.Obstacles, themeStyle);
            bool sparta = Cosmetics.IsSpartan(CosmeticSlot.Obstacles, themeStyle);
            const float w = 0.08f;
            System.Func<Color, float, Color> H = (c, g) => NeonDraw.Hdr(c, g);
            switch (index)
            {
                case 0:   // SPIKES
                    if (sparta)
                    {
                        var row = new GameObject("Soldiers").transform;
                        row.SetParent(root, false);
                        LevelGenerator.DrawSoldiers(row, 4, 0.6f, 0.7f, 1f, w, 2.6f);
                    }
                    else
                    {
                        var spikes = NeonDraw.Line(root, "Spikes", H(t.hazard, 2.6f), w, false, LevelGenerator.SpikePoints(4, 0.6f, 0.7f, dark), 6);
                        if (dark)
                        {
                            spikes.gameObject.AddComponent<FlameFlicker>();
                            Particles.DarkFlames(root, new Vector3(1.2f, 0.3f, 0f), 16f, new Vector3(2.4f, 0.3f, 0.01f), 1f, 0.3f, 7);
                        }
                    }
                    break;
                case 1:   // SAW
                {
                    var saw = new GameObject("Saw").transform;
                    saw.SetParent(root, false);
                    saw.localPosition = new Vector3(0.9f, 1.1f, 0f);
                    saw.gameObject.AddComponent<SpinZ>();
                    if (sparta)
                    {
                        NeonDraw.Line(saw, "Disc", H(Cosmetics.SpartaRed, 1.6f), 0.5f, true, NeonDraw.CirclePoints(Vector2.zero, 0.35f, 18), 6);
                        NeonDraw.Line(saw, "Rim", H(Cosmetics.SpartaGold, 2.4f), w, true, NeonDraw.CirclePoints(Vector2.zero, 0.7f, 24), 7);
                    }
                    else
                    {
                        var teeth = new Vector3[24];
                        for (int i = 0; i < teeth.Length; i++)
                        {
                            float a = i * Mathf.PI * 2f / teeth.Length, r = i % 2 == 0 ? 0.75f : 0.58f;
                            teeth[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
                        }
                        NeonDraw.Line(saw, "Teeth", H(t.hazard, 2.6f), w, true, teeth, 6);
                        NeonDraw.Line(saw, "Hub", H(t.hazard, 2.2f), w, true, NeonDraw.CirclePoints(Vector2.zero, 0.15f, 10), 6);
                    }
                    break;
                }
                case 2:   // PLATFORM
                    Block(root, new Vector2(1.2f, 1.5f), new Vector2(2.4f, 0.4f), t.fill, H(t.ground, 1.8f));
                    break;
                case 3:   // MOVING PLATFORM: the arrows tell it slides
                    Block(root, new Vector2(1.2f, 1.5f), new Vector2(2f, 0.4f), t.fill, H(t.moving, 1.8f));
                    NeonDraw.Line(root, "ArrowL", H(t.moving, 2.2f), 0.06f, false, new[] { new Vector3(-0.1f, 1.85f), new Vector3(-0.4f, 2.05f), new Vector3(-0.1f, 2.25f) }, 6);
                    NeonDraw.Line(root, "ArrowR", H(t.moving, 2.2f), 0.06f, false, new[] { new Vector3(2.5f, 1.85f), new Vector3(2.8f, 2.05f), new Vector3(2.5f, 2.25f) }, 6);
                    break;
                case 4:   // CRUMBLE: cracked
                    Block(root, new Vector2(1.2f, 1.5f), new Vector2(2.4f, 0.4f), t.fill, H(t.crumble, 1.8f));
                    NeonDraw.Line(root, "Crack", H(t.crumble, 2.2f), 0.04f, false, new[] { new Vector3(0.7f, 1.7f), new Vector3(0.85f, 1.5f), new Vector3(0.75f, 1.3f) }, 6);
                    NeonDraw.Line(root, "Crack2", H(t.crumble, 2.2f), 0.04f, false, new[] { new Vector3(1.6f, 1.7f), new Vector3(1.5f, 1.45f), new Vector3(1.65f, 1.3f) }, 6);
                    break;
                case 5:   // JUMP PAD
                    NeonDraw.Line(root, "Pad", H(t.pad, 2.4f), 0.1f, false, new[] { new Vector3(0.4f, 0.06f), new Vector3(1.6f, 0.06f) }, 6);
                    for (int i = 0; i < 2; i++)
                        NeonDraw.Line(root, "Up", H(t.pad, 2f), 0.05f, false, new[] { new Vector3(0.75f, 0.35f + i * 0.3f), new Vector3(1f, 0.55f + i * 0.3f), new Vector3(1.25f, 0.35f + i * 0.3f) }, 6);
                    break;
                case 6:   // ORB
                    NeonDraw.Line(root, "Orb", H(t.orb, 2.6f), 0.07f, true, NeonDraw.CirclePoints(new Vector2(1f, 1.8f), 0.38f, 18), 6);
                    NeonDraw.Line(root, "Core", H(t.orb, 2f), 0.05f, true, NeonDraw.CirclePoints(new Vector2(1f, 1.8f), 0.14f, 10), 6);
                    break;
                case 7:   // WIND: rising gusts
                    for (int k = 0; k < 3; k++)
                    {
                        var wave = new Vector3[8];
                        for (int i = 0; i < wave.Length; i++) wave[i] = new Vector3(0.4f + k * 0.55f + Mathf.Sin(i * 0.9f) * 0.12f, 0.1f + i * 0.35f, 0f);
                        NeonDraw.Line(root, "Wind", NeonDraw.Hdr(t.wind, 1.8f, 0.8f), 0.05f, false, wave, 6);
                    }
                    break;
                case 8:   // GRAVITY GATE
                    NeonDraw.Line(root, "Gate", H(t.gravity, 2.4f), 0.1f, false, new[] { new Vector3(1f, 0f), new Vector3(1f, 3f) }, 6);
                    NeonDraw.Line(root, "Up", H(t.gravity, 2f), 0.05f, false, new[] { new Vector3(0.6f, 2f), new Vector3(0.75f, 2.3f), new Vector3(0.9f, 2f) }, 6);
                    NeonDraw.Line(root, "Down", H(t.gravity, 2f), 0.05f, false, new[] { new Vector3(1.1f, 1f), new Vector3(1.25f, 0.7f), new Vector3(1.4f, 1f) }, 6);
                    break;
                case 9:   // SPEED PAD
                    NeonDraw.Line(root, "Pad", H(t.speed, 2.4f), 0.1f, false, new[] { new Vector3(0.2f, 0.06f), new Vector3(2f, 0.06f) }, 6);
                    for (int i = 0; i < 3; i++)
                        NeonDraw.Line(root, "Chevron", H(t.speed, 2f), 0.05f, false, new[] { new Vector3(0.5f + i * 0.45f, 0.2f), new Vector3(0.75f + i * 0.45f, 0.4f), new Vector3(0.5f + i * 0.45f, 0.6f) }, 6);
                    break;
                case 10:  // DOOR + BUTTON, in your DOORS style
                {
                    int doorStyle = Cosmetics.Mine[CosmeticSlot.Doors];
                    Color door, button;
                    TrackSkins.DoorColors(doorStyle, t.door, out door, out button);
                    NeonDraw.Line(root, "Button", H(button, 2.4f), 0.1f, false, new[] { new Vector3(0f, 0.06f), new Vector3(0.5f, 0.06f) }, 6);
                    var d = new GameObject("Door").transform;
                    d.SetParent(root, false);
                    d.localPosition = new Vector3(2f, 1.75f, 0f);
                    Block(d, Vector2.zero, new Vector2(0.5f, 3.5f), t.fill, H(door, 1.8f));
                    TrackSkins.DrawDoor(d, 0.5f, 3.5f, doorStyle);
                    break;
                }
                case 11:  // BOX
                    DrawBoxItem(root);
                    break;
                default:  // FINISH: a small checkered gate
                {
                    Color a = dark ? new Color(0.35f, 0.3f, 0.85f, 0.95f) : new Color(0.95f, 0.95f, 1f, 0.95f);
                    Color b = dark ? new Color(0.05f, 0.06f, 0.2f, 0.95f) : new Color(0.03f, 0.03f, 0.06f, 0.95f);
                    const float sq = 0.4f;
                    for (int c = 0; c < 3; c++)
                        for (int r = 0; r < 7; r++)
                            NeonDraw.Fill(root, "Check", new Vector2(1f + (c - 1) * sq, sq * 0.5f + r * sq), new Vector2(sq, sq), (c + r) % 2 == 0 ? a : b, 3);
                    var gold = H(dark ? Cosmetics.DarkLight : MJArena.UI.NeonUI.Yellow, 2.4f);
                    NeonDraw.Line(root, "Frame", gold, w, true, NeonDraw.RectPoints(new Vector2(1f, 1.4f), new Vector2(1.2f, 2.8f)), 6);
                    if (dark)
                        for (int side = -1; side <= 1; side += 2)
                            Particles.DarkFlames(root, new Vector3(1f + side * 0.7f, 1.5f, 0f), 12f, new Vector3(0.2f, 3f, 0.01f), 1f, 0.4f, 7);
                    break;
                }
            }
        }

        static void Block(Transform root, Vector2 c, Vector2 size, Color fill, Color line)
        {
            NeonDraw.Fill(root, "Fill", c, size, fill, 4);
            NeonDraw.Line(root, "Outline", line, 0.08f, true, NeonDraw.RectPoints(c, size), 5);
        }

        // ================= the end, and every frame =================

        /// <summary>Gives the camera back to the game and hides the preview.</summary>
        public void End()
        {
            StopDemos();
            ClearGallery();
            mode = Mode.Run;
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
            bool running = mode == Mode.Run && !stuck;
            if (running) man.position += Vector3.right * Speed * Time.deltaTime;
            visual.SetState(true, running ? Speed : 0f, running);
            if (stuck)
            {
                float left = frozenUntil - Time.time;
                if (left < 0.8f) freeze.Crack(1f, 24);
                if (left <= 0f) StopFreeze(true);
            }
            if (mode == Mode.Showcase && nextDemo >= 0f && Time.time >= nextDemo)
            {
                nextDemo = Time.time + DemoEvery;
                if (cycling) { demo = Shown[cycleIndex]; cycleIndex = (cycleIndex + 1) % Shown.Length; }
                PlayDemo();
            }
            if (mode == Mode.Gallery && nextGallery >= 0f && Time.time >= nextGallery)
            {
                galleryIndex = (galleryIndex + 1) % GalleryNames.Length;
                ShowGallery();
            }

            // the soap flying in its arc, then lying where it landed
            if (soapShown != null && soapAge >= 0f)
            {
                soapAge += Time.deltaTime;
                float u = Mathf.Clamp01(soapAge / SoapFlight);
                var p = Vector3.Lerp(soapFrom, soapTo, u);
                p.y += 2.5f * 4f * u * (1f - u);
                soapShown.transform.position = p;
                soapShown.transform.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, u < 1f ? -soapAge * 720f : 0f);
                if (u >= 1f)
                {
                    soapAge = -1f;
                    Explosion.Spawn(soapTo + Vector3.up * 0.2f, Cosmetics.ColorOf(CosmeticSlot.Soap, Cosmetics.Mine[CosmeticSlot.Soap]), 0.9f, 0.3f);
                }
            }

            // an endless floor: one long line under the camera, ticks fixed to the world so they scroll by
            float x = man.position.x, y = Origin.y + FloorY;
            floor.SetPosition(0, new Vector3(x - 40f, y, 0f));
            floor.SetPosition(1, new Vector3(x + 40f, y, 0f));
            float first = Mathf.Floor((x - 20f) / TickGap) * TickGap;
            for (int i = 0; i < TickCount; i++)
            {
                float tx = first + i * TickGap;
                ticks[i].SetPosition(0, new Vector3(tx, y - 0.05f, 0f));
                ticks[i].SetPosition(1, new Vector3(tx - 0.35f, y - 0.45f, 0f));
            }

            visual.Stun = Time.time < shockUntil ? StunKind.Zapped : StunKind.None;
            RunnerController.ShowShieldRings(man, rings, ShowShield ? 1 : 0, Cosmetics.Mine[CosmeticSlot.Shield]);
        }
    }

    /// <summary>The gallery's saw (or Spartan shield) turning.</summary>
    public class SpinZ : MonoBehaviour
    {
        void Update() { transform.Rotate(0f, 0f, -120f * Time.deltaTime); }
    }
}
