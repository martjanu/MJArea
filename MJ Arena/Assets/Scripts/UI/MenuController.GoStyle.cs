using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // GO styles (OBSTACLES tab): how the start countdown and the "GO!" after it look on your screen.
    public partial class MenuController
    {
        Text goFlash;
        UIShieldWall goShield;   // SPARTAN: the shield behind the number
        Text goWord;             // SPARTAN: "THIS" / "IS" in place of the number
        ParticleSystem goFire;   // DARK MAGE: smouldering flames over the whole screen during 3-2-1
        float goFlashAt = -10f;
        bool wasCounting;
        string lastCountText = "";
        float countChangedAt;
        const float GoFlashSeconds = 0.8f;

        static readonly Color[] Rainbow =
        {
            new Color(1f, 0.25f, 0.3f), new Color(1f, 0.6f, 0.15f), new Color(1f, 0.92f, 0.25f),
            new Color(0.35f, 1f, 0.45f), new Color(0.3f, 0.6f, 1f), new Color(0.7f, 0.4f, 1f),
        };

        void BuildGoFlash()
        {
            goFlash = NeonUI.Label(root, "GO!", NeonUI.Display, 110, NeonUI.Cyan, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, new Vector2(0, 10), new Vector2(600, 140));
            NeonUI.GlowText(goFlash, NeonUI.Cyan);
            goFlash.raycastTarget = false;
            goFlash.gameObject.SetActive(false);
            var sh = NeonUI.Node("GoShield", root);
            NeonUI.Place(sh, NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(150, 150));
            sh.gameObject.AddComponent<CanvasRenderer>();
            goShield = sh.gameObject.AddComponent<UIShieldWall>();
            goShield.raycastTarget = false;
            goShield.bob = false;
            goShield.lambda = false;   // the number is hammered onto it instead
            sh.gameObject.SetActive(false);
            goWord = NeonUI.Label(root, "THIS", NeonUI.Display, 64, Cosmetics.SpartaGold, TextAnchor.MiddleCenter,
                NeonUI.Center, NeonUI.Center, Vector2.zero, new Vector2(400, 120));
            NeonUI.GlowText(goWord, Cosmetics.SpartaRed);
            goWord.raycastTarget = false;
            goWord.gameObject.SetActive(false);
        }

        /// <summary>SPARTAN countdown: the number is hidden and "THIS" (3), then "IS" (2, 1 - the shield shaking)
        /// stands on the shield; the start is "SPARTA!". Same timing as the numbers.</summary>
        void PlaceGoWord(Text number, int n, bool on)
        {
            NeonUI.SetShown(goWord, on);
            if (!on) return;
            var rt = goWord.rectTransform;
            if (rt.parent != number.rectTransform.parent) rt.SetParent(number.rectTransform.parent, false);
            rt.anchorMin = number.rectTransform.anchorMin; rt.anchorMax = number.rectTransform.anchorMax;
            rt.SetAsLastSibling();
            goWord.font = number.font;
            goWord.fontSize = Mathf.RoundToInt(number.fontSize * 0.5f);
            goWord.text = n >= 3 ? "THIS" : "IS";
            Vector2 shake = n < 3 ? Random.insideUnitCircle * (n == 1 ? 5f : 2.5f) : Vector2.zero;
            rt.anchoredPosition = number.rectTransform.anchoredPosition + shake;
            rt.localScale = number.rectTransform.localScale;
            number.color = new Color(0f, 0f, 0f, 0f);
            NeonUI.SetGlow(number, new Color(0f, 0f, 0f, 0f));
            goWord.color = Cosmetics.SpartaGold;
            NeonUI.SetGlow(goWord, Cosmetics.SpartaRed);
            if (goShield.isActiveAndEnabled) goShield.rectTransform.anchoredPosition += shake;   // the shield shakes with the word
        }

        /// <summary>DARK MAGE countdown: dark flames smouldering over the whole screen (they move with the camera).</summary>
        void ShowGoFire(bool on)
        {
            if (!on)
            {
                if (goFire != null) Destroy(goFire.gameObject);
                goFire = null;
                return;
            }
            var cam = Camera.main;
            if (goFire != null || cam == null) return;
            float h = cam.orthographicSize * 2f, w = h * cam.aspect;
            // many small licking flames over a low, dark smoke: smouldering, not falling drops
            // flame tongues licking up from the bottom of the screen (stretched along their rise), embers above
            goFire = Particles.DarkFlames(cam.transform, new Vector3(0f, -h * 0.3f, 10f), 420f, new Vector3(w * 1.1f, h * 0.4f, 0.01f), 4f, 0.8f, 40);
            var main = goFire.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 900;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.6f, 0.55f, 1f, 0.95f), new Color(0.3f, 0.35f, 1f, 0.8f));
            var rend = goFire.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.12f;
            rend.lengthScale = 1.2f;
            var embers = Particles.Create(goFire.transform, Vector3.zero, Particles.Tex.Spark, 41, true);
            var em2 = embers.main;
            em2.simulationSpace = ParticleSystemSimulationSpace.Local;
            em2.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
            em2.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
            em2.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            em2.startColor = Cosmetics.DarkLight;
            em2.gravityModifier = -0.15f;
            var ee = embers.emission;
            ee.rateOverTime = 60f * Particles.Density;
            var es = embers.shape;
            es.shapeType = ParticleSystemShapeType.Box;
            es.scale = new Vector3(w * 1.1f, h * 0.4f, 0.01f);
            es.rotation = new Vector3(-90f, 0f, 0f);   // shoot them upwards
            embers.Play();
            var smoke = Particles.Create(goFire.transform, Vector3.zero, Particles.Tex.Smoke, 39, true);
            var sm = smoke.main;
            sm.simulationSpace = ParticleSystemSimulationSpace.Local;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
            sm.startSize = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            sm.startColor = new Color(0.08f, 0.08f, 0.25f, 0.55f);
            var se = smoke.emission;
            se.rateOverTime = 40f * Particles.Density;
            var ss = smoke.shape;
            ss.shapeType = ParticleSystemShapeType.Box;
            ss.scale = new Vector3(w * 1.1f, h * 0.9f, 0.01f);
            smoke.Play();
            AudioManager.Play(Sfx.DmGoFlames, 0.35f);   // a quiet crackle under the countdown
        }

        /// <summary>GO for DARK MAGE: the runner's mage blows the flames away - they stream off the right edge and go out.</summary>
        void BlowGoFire()
        {
            if (goFire == null) return;
            var root = goFire;
            goFire = null;
            root.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            // the flames are swept off to the right: a slow start that speeds up, stretched along the wind
            var gust = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.3f, 0.5f), new Keyframe(1f, 1f));
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>())
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(28f, gust);
                vel.y = new ParticleSystem.MinMaxCurve(0.5f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 1f)));
                vel.z = new ParticleSystem.MinMaxCurve(0f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 0f)));
                var pm = ps.main;
                pm.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.5f);   // (only new ones; the old fade on their own clock)
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.04f;
                pr.lengthScale = 1f;
            }
            var main = root.main;
            main.stopAction = ParticleSystemStopAction.Destroy;
            // the gust itself, from the runner
            var r = game != null ? game.runner : null;
            if (r != null)
            {
                var vis = r.GetComponentInChildren<StickmanVisual>();
                if (vis != null) vis.Blow(0.7f);   // the mage leans in and pushes the flames away
                // the gust leaving his hands: a cone of streaks rushing right
                var g = Particles.Burst(r.transform.position + new Vector3(0.7f, 0.35f, 0f), Cosmetics.DarkLight, 26, 13f, 0.13f, 0.7f, Particles.Tex.Spark);
                var gs = g.shape;
                gs.shapeType = ParticleSystemShapeType.Cone;
                gs.angle = 18f;
                gs.radius = 0.2f;
                gs.rotation = new Vector3(0f, 90f, 0f);   // the cone points right (+x)
                var gr = g.GetComponent<ParticleSystemRenderer>();
                gr.renderMode = ParticleSystemRenderMode.Stretch;
                gr.velocityScale = 0.05f;
            }
            AudioManager.Play(Sfx.DmGoBlow, 0.45f);   // a soft wind, not a blast
        }

        /// <summary>SPARTAN GO: the shield behind a countdown number, dropping in when the number changes.</summary>
        void PlaceGoShield(Text number, float age, bool on)
        {
            NeonUI.SetShown(goShield, on);
            if (!on) return;
            var rt = goShield.rectTransform;
            if (rt.parent != number.rectTransform.parent) rt.SetParent(number.rectTransform.parent, false);
            rt.anchorMin = number.rectTransform.anchorMin; rt.anchorMax = number.rectTransform.anchorMax;   // placed the same way as the number
            rt.SetSiblingIndex(Mathf.Max(0, number.rectTransform.GetSiblingIndex() - 1));
            float drop = Mathf.Max(0f, 0.12f - age) / 0.12f;
            rt.anchoredPosition = number.rectTransform.anchoredPosition - new Vector2(0f, 4f) + new Vector2(0f, drop * 140f);
        }

        /// <summary>Styles whichever countdown is on screen and shows "GO!" the moment it ends.</summary>
        void UpdateGoStyle()
        {
            Text number = null;
            if (current == ScreenId.Practice && practiceCountdownRoot != null && practiceCountdownRoot.gameObject.activeInHierarchy) number = practiceCountdown;
            else if (current == ScreenId.Match && countdownRoot != null && countdownRoot.gameObject.activeInHierarchy) number = countdownBig;
            bool counting = number != null;
            int style = current == ScreenId.Match ? RoomGoStyle() : Cosmetics.Mine[CosmeticSlot.Go];

            if (counting)
            {
                if (number.text != lastCountText) { lastCountText = number.text; countChangedAt = Time.unscaledTime; }
                int n;
                int.TryParse(number.text, out n);
                StyleCountText(number, style, n, Time.unscaledTime - countChangedAt, Vector2.zero);
                bool sparta = Cosmetics.IsSpartan(CosmeticSlot.Go, style);
                PlaceGoShield(number, Time.unscaledTime - countChangedAt, sparta);
                PlaceGoWord(number, n, sparta);
                ShowGoFire(Cosmetics.IsDarkMage(CosmeticSlot.Go, style));
            }
            else if (current != ScreenId.Customize) { NeonUI.SetShown(goShield, false); NeonUI.SetShown(goWord, false); }
            if (!counting && wasCounting && (current == ScreenId.Practice || current == ScreenId.Match))
            {
                goFlashAt = Time.unscaledTime;
                if (Cosmetics.IsDarkMage(CosmeticSlot.Go, style)) BlowGoFire();
                GoBurst(style);
            }
            if (!counting && goFire != null) ShowGoFire(false);   // left during the countdown
            wasCounting = counting;
            if (!counting) lastCountText = "";

            float age = Time.unscaledTime - goFlashAt;
            bool flash = age < GoFlashSeconds && (current == ScreenId.Practice || current == ScreenId.Match);
            NeonUI.SetShown(goFlash, flash);
            if (flash)
            {
                bool sparta = Cosmetics.IsSpartan(CosmeticSlot.Go, style);
                goFlash.text = sparta ? "SPARTA!" : (style == 8 ? "BOOM!" : (style == 3 ? "GO! GO!" : "GO!"));
                StyleCountText(goFlash, style, 0, age, new Vector2(0f, 10f));
                if (sparta) NeonUI.SetGlow(goFlash, Cosmetics.SpartaRed);   // big gold letters, a red glow edge
                var c = goFlash.color;
                c.a = Mathf.Clamp01((GoFlashSeconds - age) / 0.3f);
                goFlash.color = c;
            }
        }

        /// <summary>The GO style shown in a match: online, a room host wearing a unique set in full (DARK MAGE /
        /// SPARTAN) shows its countdown to the whole room; otherwise (and in a bot match, where you are the host) your own.</summary>
        static int RoomGoStyle()
        {
            int mine = Cosmetics.Mine[CosmeticSlot.Go];
            var ms = MJArena.Net.MatchState.Instance;
            if (ms == null || ms.Object == null || !ms.Object.IsValid) return mine;
            foreach (var np in MJArena.Net.NetPlayer.All)
            {
                if (np == null || np.Object == null || !np.Object.IsValid || np.IsBot || np.Owner != ms.Host) continue;
                return Cosmetics.FullSet(np.Look) != Cosmetics.SecretSet.None ? np.Look[CosmeticSlot.Go] : mine;
            }
            return mine;
        }

        /// <summary>Colour, glow and motion of a countdown number (n = 3, 2, 1; 0 = the GO).</summary>
        static void StyleCountText(Text t, int style, int n, float age, Vector2 basePos)
        {
            Color c;
            Vector2 offset = Vector2.zero;
            float punch = 1f + Mathf.Max(0f, 0.3f - age) * 1.2f;   // pops in, settles
            Vector3 scale = Vector3.one * punch;
            switch (style)
            {
                case 1:   // RACE LIGHTS: red, red, amber - then green
                    c = n == 0 ? new Color(0.35f, 1f, 0.45f) : (n == 1 ? new Color(1f, 0.75f, 0.2f) : new Color(1f, 0.25f, 0.3f));
                    break;
                case 2:   // FIREWORKS
                    c = n == 0 ? Color.white : Rainbow[(n * 2) % Rainbow.Length];
                    break;
                case 3:   // RETRO: flat yellow, steps instead of a smooth pop
                    c = new Color(1f, 0.9f, 0.25f);
                    scale = Vector3.one * (age < 0.15f ? 1.25f : 1f);
                    break;
                case 4:   // NEON SIGN: flickers like a tube warming up
                    c = new Color(0.75f, 0.45f, 1f);
                    if (Random.value < 0.12f) c.a = 0.25f;
                    break;
                case 5:   // BOOM: big orange punch
                    c = new Color(1f, 0.55f, 0.15f);
                    scale = Vector3.one * (1f + Mathf.Max(0f, 0.35f - age) * 2.5f);
                    break;
                case 6:   // RAINBOW: colours cycle
                    c = Rainbow[Mathf.FloorToInt(Time.unscaledTime * 8f) % Rainbow.Length];
                    break;
                case 7:   // GLITCH: jumps around in red / green / blue
                    c = Random.value < 0.33f ? new Color(1f, 0.2f, 0.25f) : (Random.value < 0.5f ? new Color(0.3f, 1f, 0.4f) : new Color(0.3f, 0.5f, 1f));
                    offset = Random.insideUnitCircle * 6f;
                    break;
                case 8:   // BOMB: red, shaking more as it gets close
                    c = new Color(1f, 0.25f, 0.2f);
                    offset = Random.insideUnitCircle * (n == 0 ? 10f : (4 - n) * 2.5f);
                    break;
                case 11:  // SPARTAN: the number glows gold, hammered onto the shield
                    c = new Color(1f, 0.85f, 0.4f);
                    scale = Vector3.one * (age < 0.12f ? 1.15f : 1f);
                    break;
                case 10:  // DARK MAGE: flaming runes - light blue, flickering, rising a little
                    c = Random.value < 0.15f ? new Color(0.55f, 0.45f, 1f) : Cosmetics.DarkLight;
                    offset = new Vector2(Random.Range(-1.5f, 1.5f), Mathf.Min(age, 0.6f) * 14f);
                    break;
                case 9:   // LASER: drawn in from the left
                    c = new Color(1f, 0.3f, 0.35f);
                    scale = new Vector3(Mathf.Clamp01(age / 0.25f), 1f, 1f);
                    break;
                default:
                    c = NeonUI.Cyan;
                    break;
            }
            t.color = c;
            NeonUI.SetGlow(t, c);
            t.rectTransform.localScale = scale;
            t.rectTransform.anchoredPosition = basePos + offset;
        }

        /// <summary>World effects at the GO for some styles (fireworks, a boom).</summary>
        static void GoBurst(int style)
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (style == 2)
                for (int i = 0; i < 5; i++)
                {
                    Vector3 p = cam.ViewportToWorldPoint(new Vector3(Random.Range(0.25f, 0.75f), Random.Range(0.6f, 0.9f), 10f));
                    p.z = 0f;
                    Explosion.Spawn(p, Rainbow[i % Rainbow.Length], 2f, 0.6f);
                }
            else if (style == 11)
            {
                // the shield shatters into gold shards with a flash
                Vector3 p = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.55f, 10f));
                p.z = 0f;
                Explosion.Spawn(p, Cosmetics.HotGold, 3f, 0.4f);
                Particles.GoldShards(p);
                AudioManager.Play(AudioManager.Has(Sfx.SpSparta) ? Sfx.SpSparta : Sfx.SpShatter, 1f);
                CameraFollow.Shake(0.25f, 0.35f);
            }
            else if (style == 5 || style == 8)
            {
                Vector3 p = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.6f, 10f));
                p.z = 0f;
                Explosion.Spawn(p, new Color(1f, 0.55f, 0.15f), 4f, 0.5f);
            }
        }
    }
}
