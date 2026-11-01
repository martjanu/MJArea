using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // GO styles (OBSTACLES tab): how the start countdown and the "GO!" after it look on your screen.
    public partial class MenuController
    {
        Text goFlash;
        UIShieldWall goShield;   // SPARTAN: the shield behind the number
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
                PlaceGoShield(number, Time.unscaledTime - countChangedAt, Cosmetics.IsSpartan(CosmeticSlot.Go, style));
            }
            else if (current != ScreenId.Customize) NeonUI.SetShown(goShield, false);
            if (!counting && wasCounting && (current == ScreenId.Practice || current == ScreenId.Match))
            {
                goFlashAt = Time.unscaledTime;
                GoBurst(style);
            }
            wasCounting = counting;
            if (!counting) lastCountText = "";

            float age = Time.unscaledTime - goFlashAt;
            bool flash = age < GoFlashSeconds && (current == ScreenId.Practice || current == ScreenId.Match);
            NeonUI.SetShown(goFlash, flash);
            if (flash)
            {
                goFlash.text = style == 8 ? "BOOM!" : (style == 3 ? "GO! GO!" : "GO!");
                StyleCountText(goFlash, style, 0, age, new Vector2(0f, 10f));
                var c = goFlash.color;
                c.a = Mathf.Clamp01((GoFlashSeconds - age) / 0.3f);
                goFlash.color = c;
            }
        }

        /// <summary>The GO style shown in a match: online, a room host wearing a unique set's GO (DARK MAGE / SPARTAN)
        /// shows it to the whole room; otherwise (and in a bot match, where you are the host) your own.</summary>
        static int RoomGoStyle()
        {
            int mine = Cosmetics.Mine[CosmeticSlot.Go];
            var ms = MJArena.Net.MatchState.Instance;
            if (ms == null || ms.Object == null || !ms.Object.IsValid) return mine;
            foreach (var np in MJArena.Net.NetPlayer.All)
            {
                if (np == null || np.Object == null || !np.Object.IsValid || np.IsBot || np.Owner != ms.Host) continue;
                int host = np.Look[CosmeticSlot.Go];
                return Cosmetics.IsDarkMage(CosmeticSlot.Go, host) || Cosmetics.IsSpartan(CosmeticSlot.Go, host) ? host : mine;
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
                AudioManager.Play(Sfx.SpShatter, 0.9f);
            }
            else if (style == 10)
                for (int i = 0; i < 6; i++)
                {
                    Vector3 p = cam.ViewportToWorldPoint(new Vector3(0.3f + i * 0.08f, Random.Range(0.45f, 0.7f), 10f));
                    p.z = 0f;
                    Explosion.Spawn(p, i % 2 == 0 ? Cosmetics.DarkLight : new Color(0.3f, 0.35f, 1f), 1.6f, 0.5f);
                    var fire = Particles.DarkFlames(null, p, 60f, new Vector3(1.2f, 0.2f, 0.01f), 2.5f, 0.5f, 31);   // the runes burst into dark fire
                    fire.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var fm = fire.main;
                    fm.loop = false; fm.duration = 0.4f; fm.stopAction = ParticleSystemStopAction.Destroy;
                    fire.Play();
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
