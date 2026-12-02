using MJArena.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Mystery box HUD: what you have, what you just got, fog.
    public partial class MenuController
    {
        Text effectLabel, toastTitle, toastHint, soapSpeedLabel;
        int soapSpeedShown = -1;
        // MARATHON 10 KM: your STAMINA so far, and the button that fires the kept SPEED BOOST (once a run)
        Text staminaLabel;
        Button boostButton;
        int staminaShown = -1, boostShownKey = -1;
        bool reelMarathon;
        RectTransform fogRamp, fogSolid;
        UIFlames fogFlames;   // DARK MAGE fog: its edge burns
        ParticleSystem fogFire;   // ... with real dark flames in the world too
        CanvasGroup fogGroup, toastGroup;
        float toastAge = 99f, fogAge;
        RunnerController boxRunner;
        BoxEffect shownEffect;
        int shownEffectTenths = -1;
        const float ToastSeconds = 2.4f, FogMeters = 8f;
        static readonly Color FogColor = new Color(0.13f, 0.13f, 0.19f, 0.985f);   // grey-blue smoke, hides the track
        static readonly Color DustColor = new Color(0.165f, 0.055f, 0.24f, 0.985f);  // SPARTAN: the violet-black Shadow of the Persian Empire
        Image fogRampImg, fogSolidImg;
        UIMaskWall fogShields;   // SPARTAN: gold Immortal masks and spear tips along the fog edge

        // the box opening: a short reel of effect names in a neon frame that slows down and lands on what you got.
        // Only a show - the effect is already on (a reel that held it back would cost a jump).
        RectTransform reelFrame;
        float reelAge = 99f, popAge = 99f;
        int reelStep = -1;
        string reelTitle, reelHint;
        Color reelColor;
        BoxEffect reelLast;
        bool reelSprint;
        const float ReelSeconds = 0.6f, PopSeconds = 0.22f, ToastFadeIn = 0.12f;
        const int ReelSteps = 9;

        void BuildBoxHud()
        {
            // fog goes behind every screen (first child of the canvas), the rest on top
            var canvasT = root.parent;
            var fog = NeonUI.Node("Fog", canvasT);
            fog.SetAsFirstSibling();
            NeonUI.Stretch(fog);
            fogGroup = fog.gameObject.AddComponent<CanvasGroup>();
            fogGroup.blocksRaycasts = false;
            var rampTex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 64; i++) rampTex.SetPixel(i, 0, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, i / 63f)));
            rampTex.Apply();
            var rampSprite = Sprite.Create(rampTex, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f));
            var ramp = NeonUI.Img(fog, "Ramp", rampSprite, FogColor, false);
            fogRampImg = ramp;
            fogRamp = ramp.rectTransform;
            var solid = NeonUI.Img(fog, "Solid", null, FogColor, false);
            fogSolidImg = solid;
            fogSolid = solid.rectTransform;
            foreach (var rt in new[] { fogRamp, fogSolid })
            {
                rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 0.5f);
                rt.offsetMin = new Vector2(0f, -NeonUI.Bleed); rt.offsetMax = new Vector2(0f, NeonUI.Bleed);
            }
            var flames = NeonUI.Node("Flames", fog);
            flames.anchorMin = new Vector2(0f, 0f); flames.anchorMax = new Vector2(0f, 1f); flames.pivot = new Vector2(1f, 0.5f);
            flames.offsetMin = new Vector2(0f, -NeonUI.Bleed); flames.offsetMax = new Vector2(0f, NeonUI.Bleed);
            flames.gameObject.AddComponent<CanvasRenderer>();   // (code-made graphics need one, it is not always added for us)
            fogFlames = flames.gameObject.AddComponent<UIFlames>();
            fogFlames.raycastTarget = false;
            var shields = NeonUI.Node("Shields", fog);
            shields.anchorMin = new Vector2(0f, 0f); shields.anchorMax = new Vector2(0f, 1f); shields.pivot = new Vector2(0.5f, 0.5f);
            shields.offsetMin = new Vector2(0f, -NeonUI.Bleed); shields.offsetMax = new Vector2(0f, NeonUI.Bleed);
            shields.gameObject.AddComponent<CanvasRenderer>();
            fogShields = shields.gameObject.AddComponent<UIMaskWall>();
            fogShields.count = 9;
            fogShields.raycastTarget = false;
            fog.gameObject.SetActive(false);

            effectLabel = NeonUI.Label(root, "", NeonUI.Display, 15, Color.white, TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(26, -76), new Vector2(420, 22));
            effectLabel.gameObject.SetActive(false);
            soapSpeedLabel = NeonUI.Label(root, "", NeonUI.Display, 13, BoxEffects.ColorOf(BoxEffect.Soap), TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(26, -98), new Vector2(420, 20));
            soapSpeedLabel.raycastTarget = false;
            soapSpeedLabel.gameObject.SetActive(false);
            staminaLabel = NeonUI.Label(root, "", NeonUI.Display, 15, BoxEffects.ColorOf(BoxEffect.Stamina), TextAnchor.MiddleLeft,
                NeonUI.TopLeft, NeonUI.TopLeft, new Vector2(26, -76), new Vector2(420, 22));
            staminaLabel.raycastTarget = false;
            NeonUI.GlowText(staminaLabel, BoxEffects.ColorOf(BoxEffect.Stamina));
            staminaLabel.gameObject.SetActive(false);
            // big, on the right above the progress strip: a thumb reaches it while the other taps to jump
            boostButton = NeonUI.Button(root, "BOOST", ButtonStyle.Primary, 15, NeonUI.BottomRight, NeonUI.BottomRight, new Vector2(-24, 250), new Vector2(80, 38));   // small (only "x1.55"), up in the sky under the gear: clear of the track and the toasts
            // GALAXY RUN: a tap in the top half means "up a lane" - but not a tap on this button
            GameInput.IgnoreAt = p => boostButton != null && boostButton.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)boostButton.transform, p, null);
            boostButton.onClick.AddListener(() => { if (game.runner != null) game.runner.FireBoost(); });
            boostButton.gameObject.SetActive(false);

            var toast = NeonUI.Node("BoxToast", root);
            // above the progress strip at the very bottom
            NeonUI.Place(toast, NeonUI.BottomCenter, NeonUI.BottomCenter, new Vector2(0, 42), new Vector2(560, 64));
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            reelFrame = NeonUI.Box(toast, "Reel", NeonUI.Alpha(NeonUI.Surface, 0.85f), NeonUI.Cyan, 0.35f);
            NeonUI.Place(reelFrame, NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, 2), new Vector2(320, 36));
            foreach (var g in reelFrame.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            reelFrame.gameObject.SetActive(false);
            toastTitle = NeonUI.Label(toast, "", NeonUI.Display, 24, Color.white, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, 0), new Vector2(560, 32));
            NeonUI.GlowText(toastTitle, Color.white);
            toastHint = NeonUI.Label(toast, "", NeonUI.Body, 14, NeonUI.TextColor, TextAnchor.MiddleCenter,
                NeonUI.TopCenter, NeonUI.TopCenter, new Vector2(0, -32), new Vector2(560, 22));
            toast.gameObject.SetActive(false);
        }

        /// <summary>The big message at the bottom of the screen, in the given colour (with a matching glow).</summary>
        void ShowToast(string title, string hint, Color c)
        {
            reelAge = 99f;   // a newer message stops a box reel still spinning
            toastTitle.rectTransform.anchoredPosition = Vector2.zero;
            toastAge = 0f;
            toastTitle.text = title;
            toastTitle.color = c;
            NeonUI.SetGlow(toastTitle, c);
            toastHint.text = hint;
        }

        void OnBoxTaken(BoxEffect e)
        {
            var r = game.runner;
            bool straight = r != null && game.level != null && game.level.OnStraight(r.Distance);
            string title = BoxEffects.Title(e);
            if (e == BoxEffect.LoserBoost && r != null) title += "  +" + r.LoserBonusPercent + "%";
            if (e == BoxEffect.Shield && r != null && r.ShieldLayers > 1) title += "  x" + r.ShieldLayers;
            if (e == BoxEffect.Soap) title = Cosmetics.StyleName(CosmeticSlot.Soap, Cosmetics.Mine[CosmeticSlot.Soap]);   // your own soap
            string hint = BoxEffects.Hint(e, straight);
            if (e == BoxEffect.Freeze && r != null && r.FrozeOthers)
            {
                title = "ICE STORM!";
                hint = "Every rival is frozen for " + BoxEffects.SprintFreezeSeconds.ToString("0") + " s (a shield stops it)";
            }
            else if (e == BoxEffect.Freeze && straight && r != null && r.StraightFreezes > 0)
                hint += "  ·  FREEZE " + r.StraightFreezes + "/" + BoxEffects.FreezeOthersFrom
                        + (r.StraightFreezes == BoxEffects.FreezeOthersFrom - 1 ? ": the next one freezes every rival" : "");
            if (e == BoxEffect.Lightning && r != null)
                hint = "Strikes " + r.LightningTargetsNow + " rivals: 1 s stun" + (r.LightningBoxes > 1 ? "  ·  +1 with every LIGHTNING" : "");
            if (e == BoxEffect.Soap && r != null && r.SprintSoaps > 0)
                hint = "Thrown ahead  ·  you: +" + r.SoapSpeedPercent + "% speed for this run";
            bool marathon = game.level != null && game.level.IsMarathon;
            if (marathon && r != null)
            {
                if (e == BoxEffect.Stamina) hint = "Faster until the finish  ·  STAMINA now +" + r.StaminaPercent + "%";
                else if (e == BoxEffect.SpeedBoost)
                {
                    title = r.BoostFired ? "SPEED BOOST" : "SPEED BOOST  x" + r.KeptBoostFactor.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture);
                    hint = r.BoostFired ? "Already used this run - nothing more" : "Kept: press BOOST when you want it (15 s, once)  ·  more boxes make it stronger";
                }
            }
            reelMarathon = marathon;
            StartReel(title, hint, BoxEffects.ColorOf(e), straight);
            if (e == BoxEffect.Fog)
            {
                fogAge = 0f;
                if (Cosmetics.IsDarkMage(CosmeticSlot.Fog, Cosmetics.Mine[CosmeticSlot.Fog])) AudioManager.Play(Sfx.DmFog, 0.8f);
                else if (Cosmetics.IsSpartan(CosmeticSlot.Fog, Cosmetics.Mine[CosmeticSlot.Fog])) AudioManager.Play(Sfx.SpFog, 0.8f);   // the Persian army marching in
            }
        }

        /// <summary>Struck by lightning, slipped on soap, or slowed by a strike nearby.</summary>
        void OnStunned(StunKind k)
        {
            if (k == StunKind.Zapped) ShowToast("ZAPPED!", "Struck by lightning", BoxEffects.ColorOf(BoxEffect.Lightning));
            else if (k == StunKind.Cursed && boxRunner != null && boxRunner.CursedByBook) ShowToast("CURSED!", "A magic book turned you into a frog", Cosmetics.DarkLight);
            else if (k == StunKind.Slipped || k == StunKind.Cursed || k == StunKind.Surfed) ShowToast("SLIPPED!", "On someone's " + Soap.LastSlipName, BoxEffects.ColorOf(BoxEffect.Soap));
            else if (k == StunKind.Jolted) ShowToast("JOLTED", "Lightning close by - slower for a second", BoxEffects.ColorOf(BoxEffect.Lightning));
        }

        /// <summary>You crossed the finish line.</summary>
        void OnCrossed() { ShowToast("FINISH!", "You made it to the line", NeonUI.Yellow); }

        /// <summary>SECOND LIFE just saved you.</summary>
        void OnSaved(BoxEffect e)
        {
            if (e == BoxEffect.Shield) ShowToast("SHIELD BROKE", "It stopped the freeze", BoxEffects.ColorOf(e));
            else ShowToast("SECOND LIFE!", "Back 10 m - keep going", BoxEffects.ColorOf(e));
        }

        /// <summary>MARATHON: the STAMINA line and the BOOST button (B or Shift on a keyboard).</summary>
        void UpdateMarathonHud(RunnerController r, bool live)
        {
            bool marathon = live && game.level != null && game.level.IsMarathon;
            int sta = marathon ? r.StaminaPercent : 0;
            NeonUI.SetShown(staminaLabel, sta > 0);
            if (sta > 0)
            {
                // under the effect line when one is shown (the SPEED BOOST while it runs)
                var rt = staminaLabel.rectTransform;
                float y = effectLabel.gameObject.activeSelf ? -98f : -76f;
                if (!Mathf.Approximately(rt.anchoredPosition.y, y)) rt.anchoredPosition = new Vector2(26f, y);
                if (sta != staminaShown) { staminaShown = sta; staminaLabel.text = "STAMINA +" + sta + "%"; }
            }
            // the button is only the kept boost's factor; it goes away once fired (developer 2026-12-01)
            bool show = marathon && r.KeptBoosts > 0 && !r.BoostFired;
            NeonUI.SetShown(boostButton, show);
            if (!show) { boostShownKey = -1; return; }
            int key = r.KeptBoosts;
            if (key != boostShownKey)
            {
                boostShownKey = key;
                NeonUI.SetText(boostButton, "x" + r.KeptBoostFactor.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture));
                NeonUI.SetEnabled(boostButton, r.CanFireBoost);
            }
            if (r.CanFireBoost)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && (kb.bKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame)) r.FireBoost();
            }
        }

        /// <summary>You fired your SPEED BOOST: a big message.</summary>
        void OnBoostLaunched()
        {
            var r = game.runner;
            ShowToast("SPEED BOOST  x" + (r != null ? r.CurrentBoostFactor.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : ""), "15 seconds - go go go!", BoxEffects.ColorOf(BoxEffect.SpeedBoost));
            popAge = 0f;
        }

        /// <summary>A rival's ICE STORM caught you.</summary>
        void OnIcedByRival()
        {
            ShowToast("FROZEN!", "A rival's ICE STORM froze everyone", BoxEffects.ColorOf(BoxEffect.Freeze));
        }

        /// <summary>Listens to this runner's box / finish events (null: stop listening).</summary>
        void WatchRunner(RunnerController r)
        {
            if (r == boxRunner) return;
            if (boxRunner != null) { boxRunner.BoxTaken -= OnBoxTaken; boxRunner.Saved -= OnSaved; boxRunner.Crossed -= OnCrossed; boxRunner.Stunned -= OnStunned; boxRunner.IcedByRival -= OnIcedByRival; boxRunner.BoostLaunched -= OnBoostLaunched; }
            boxRunner = r;
            if (r != null) { r.BoxTaken += OnBoxTaken; r.Saved += OnSaved; r.Crossed += OnCrossed; r.Stunned += OnStunned; r.IcedByRival += OnIcedByRival; r.BoostLaunched += OnBoostLaunched; }
        }

        /// <summary>Starts the box-opening reel; it lands on `title` and then shows like any other message.</summary>
        void StartReel(string title, string hint, Color c, bool sprint)
        {
            reelTitle = title; reelHint = hint; reelColor = c; reelSprint = sprint;
            reelAge = 0f; reelStep = -1; popAge = 99f;
            reelLast = BoxEffect.None;
            toastAge = 0f;
            toastHint.text = "";
        }

        /// <summary>The reel: names flick by, slowing down (ease-out), each sliding in from above; then the real
        /// one lands with a pop and the frame takes its colour.</summary>
        void UpdateReel()
        {
            var title = toastTitle.rectTransform;
            bool spinning = reelAge < ReelSeconds;
            NeonUI.SetShown(reelFrame, spinning || popAge < PopSeconds * 3f);
            if (spinning)
            {
                reelAge += Mathf.Min(Time.unscaledDeltaTime, 0.05f);   // (a frame hitch doesn't skip the reel)
                toastAge = Mathf.Min(reelAge, ToastFadeIn);   // fades in, then stays up while it spins
                if (reelAge >= ReelSeconds)
                {
                    ShowToast(reelTitle, reelHint, reelColor);
                    toastAge = ToastFadeIn;   // (already in: no second fade-in)
                    popAge = 0f;
                    NeonUI.SetBoxColors(reelFrame, NeonUI.Alpha(NeonUI.Surface, 0.85f), reelColor, 0.6f);
                    title.anchoredPosition = Vector2.zero;
                    AudioManager.Play(Sfx.Click, 0.6f, 1.25f);
                }
                else
                {
                    float p = reelAge / ReelSeconds;
                    float eased = 1f - (1f - p) * (1f - p);
                    int step = Mathf.Min(ReelSteps - 1, Mathf.FloorToInt(eased * ReelSteps));
                    if (step != reelStep)
                    {
                        reelStep = step;
                        var pool = reelMarathon ? BoxEffects.Marathon : reelSprint ? BoxEffects.Sprint : BoxEffects.All;
                        BoxEffect e;
                        do e = pool[Random.Range(0, pool.Length)]; while (e == reelLast && pool.Length > 1);
                        reelLast = e;
                        Color c = BoxEffects.ColorOf(e);
                        toastTitle.text = BoxEffects.Title(e);
                        toastTitle.color = c;
                        NeonUI.SetGlow(toastTitle, c);
                        NeonUI.SetBoxColors(reelFrame, NeonUI.Alpha(NeonUI.Surface, 0.85f), NeonUI.Alpha(c, 0.8f), 0.3f);
                        AudioManager.Play(Sfx.Tick, 0.25f, 1f + step * 0.06f);
                    }
                    // each name slides down into place within the first part of its step
                    float stepLen = ReelSeconds / ReelSteps;
                    float inStep = Mathf.Repeat(reelAge, stepLen) / stepLen;
                    title.anchoredPosition = new Vector2(0f, Mathf.Lerp(10f, 0f, Mathf.Clamp01(inStep * 2.5f)));
                }
            }
            // the landing pop: a quick swell back to normal size
            if (popAge < PopSeconds * 3f) popAge += Time.unscaledDeltaTime;
            float s = popAge < PopSeconds ? Mathf.Lerp(1.3f, 1f, Mathf.SmoothStep(0f, 1f, popAge / PopSeconds)) : 1f;
            title.localScale = new Vector3(s, s, 1f);
        }

        void UpdateBoxHud()
        {
            if (effectLabel == null) return;
            var r = game.runner;
            WatchRunner(r);
            bool inRun = game.Status == MultiplayerGame.State.Practice || game.Status == MultiplayerGame.State.BotMatch
                         || game.Status == MultiplayerGame.State.InRoom;
            bool live = inRun && r != null && r.IsRunning && !r.IsDead;

            // what you have right now: "SPEED BOOST  12.3s  +  SHIELD" (redone only when the tenths change)
            var shown = live ? r.BadgeEffect : BoxEffect.None;
            bool showStatus = shown != BoxEffect.None && shown != BoxEffect.Teleport;
            NeonUI.SetShown(effectLabel, showStatus);
            if (showStatus)
            {
                bool plusShield = r.HasShield && shown != BoxEffect.Shield;
                float left = shown == BoxEffect.Shield ? r.ShieldSecondsLeft : r.EffectSecondsLeft;
                int tenths = Mathf.RoundToInt(left * 10f) * 8 + (plusShield ? 4 : 0) + r.ShieldLayers;
                if (shown != shownEffect || tenths != shownEffectTenths)
                {
                    shownEffect = shown;
                    shownEffectTenths = tenths;
                    // LOSER BOOST shows its bonus as it changes (it shrinks while you catch up)
                    string bonus = shown == BoxEffect.LoserBoost ? " +" + r.LoserBonusPercent + "%" : "";
                    // several shields: "SHIELD x2"
                    string stack = r.ShieldLayers > 1 ? " x" + r.ShieldLayers : "";
                    if (shown == BoxEffect.Shield) bonus = stack;
                    effectLabel.text = BoxEffects.Title(shown) + bonus + "  " + (Mathf.RoundToInt(left * 10f) / 10f).ToString("0.0") + "s" + (plusShield ? "  +  SHIELD" + stack : "");
                    effectLabel.color = BoxEffects.ColorOf(shown);
                }
            }

            // SPRINT 1 KM: the speed every PINK SOAP has added this run (it stays to the end; under the effect line)
            int soapPct = live ? r.SoapSpeedPercent : 0;
            NeonUI.SetShown(soapSpeedLabel, soapPct > 0);
            UpdateMarathonHud(r, live);
            // right under the distance when no effect line is up, else under the effect line (no empty gap)
            var soapRt = soapSpeedLabel.rectTransform;
            float soapY = showStatus ? -98f : -76f;
            if (!Mathf.Approximately(soapRt.anchoredPosition.y, soapY)) soapRt.anchoredPosition = new Vector2(26f, soapY);
            if (soapPct > 0 && soapPct != soapSpeedShown)
            {
                soapSpeedShown = soapPct;
                soapSpeedLabel.text = "SOAP SPEED +" + soapPct + "%";
            }

            // what you just got (bottom of the screen): first the reel, then the message
            UpdateReel();
            toastAge += Time.unscaledDeltaTime;
            bool showToast = toastAge < ToastSeconds && inRun;
            NeonUI.SetShown(toastGroup, showToast);
            if (showToast) toastGroup.alpha = Mathf.Clamp01(Mathf.Min(toastAge / ToastFadeIn, (ToastSeconds - toastAge) / 0.5f));

            // fog: only ~8 m ahead of you is visible
            Vector3 fogEdge = Vector3.zero;
            float fogAlpha = 0f;
            bool fogOn = false;
            if (live && r.Effect == BoxEffect.Fog)
            {
                fogAge += Time.deltaTime;
                fogAlpha = Mathf.Clamp01(Mathf.Min(fogAge / 0.5f, r.EffectSecondsLeft / 0.6f));
                fogEdge = r.transform.position + new Vector3(FogMeters, 0f, 0f);
                fogOn = true;
            }
            else if (current == ScreenId.Customize && stage != null && stage.FogEdge.HasValue)
            {
                fogEdge = stage.FogEdge.Value;   // the EFFECTS showcase rolls the fog in
                fogAlpha = stage.FogAlpha;
                fogOn = true;
            }
            fogOn &= Camera.main != null;
            NeonUI.SetShown(fogGroup, fogOn);
            if (fogOn)
            {
                fogGroup.alpha = fogAlpha;
                var canvasRt = (RectTransform)root.parent;
                Vector3 sp = Camera.main.WorldToScreenPoint(fogEdge);
                Vector2 local;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out local);
                float x = local.x + canvasRt.rect.width * 0.5f;   // from the canvas' left edge
                const float rampW = 140f;
                fogRamp.anchoredPosition = new Vector2(x, 0f);
                fogRamp.sizeDelta = new Vector2(rampW, fogRamp.sizeDelta.y);
                fogSolid.anchoredPosition = new Vector2(x + rampW - 1f, 0f);
                fogSolid.sizeDelta = new Vector2(Mathf.Max(0f, canvasRt.rect.width - x - rampW + NeonUI.Bleed), fogSolid.sizeDelta.y);
                // DARK MAGE: dark flames along the fog's edge (where the solid smoke starts)
                bool burning = Cosmetics.IsDarkMage(CosmeticSlot.Fog, Cosmetics.Mine[CosmeticSlot.Fog]);
                bool sparta = Cosmetics.IsSpartan(CosmeticSlot.Fog, Cosmetics.Mine[CosmeticSlot.Fog]);
                Color dust = sparta ? DustColor : FogColor;
                if (fogSolidImg.color != dust) { fogSolidImg.color = dust; fogRampImg.color = dust; }
                NeonUI.SetShown(fogShields, sparta);
                if (sparta)
                {
                    var srt = fogShields.rectTransform;
                    srt.anchoredPosition = new Vector2(x + rampW * 0.7f, 0f);
                    srt.sizeDelta = new Vector2(70f, srt.sizeDelta.y);
                }
                NeonUI.SetShown(fogFlames, burning);
                if (burning && fogFire == null)
                    fogFire = Particles.DarkFlames(null, Vector3.zero, 70f, new Vector3(0.6f, 16f, 0.01f), 2f, 0.6f, 40);
                if (fogFire != null)
                {
                    var fe = fogFire.emission;
                    fe.enabled = burning;
                    fogFire.transform.position = fogEdge + new Vector3(1.2f, 0f, 0f);
                }
                if (burning)
                {
                    var frt = fogFlames.rectTransform;
                    frt.anchoredPosition = new Vector2(x + rampW * 0.6f, 0f);
                    frt.sizeDelta = new Vector2(90f, frt.sizeDelta.y);
                }
            }
            else
            {
                fogAge = 0f;
                if (fogFire != null) { var fe = fogFire.emission; fe.enabled = false; }
            }
        }
    }
}
