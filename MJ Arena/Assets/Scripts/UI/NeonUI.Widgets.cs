using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    // Bigger pieces built from the NeonUI blocks: scroll lists, steppers, headers, the logo,
    // name tags, the countdown and the HUD distance labels.
    public static partial class NeonUI
    {
        /// <summary>Full-screen backgrounds bleed past the safe area so the notch strip is covered too.</summary>
        public const float Bleed = 400f;

        public static void FullScreen(RectTransform rt)
        {
            Stretch(rt, -Bleed, -Bleed, -Bleed, -Bleed);
        }

        /// <summary>Anchors to the top edge, stretched between left/right insets: `top` below the edge, `height` tall.</summary>
        public static RectTransform TopStretch(RectTransform rt, float top, float height, float left = 0, float right = 0)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>
        /// Touch-friendly vertical ScrollRect filling <paramref name="area"/>, with a thin auto-hiding
        /// scrollbar on the right. Returns the content node (top-anchored, full width).
        /// </summary>
        public static RectTransform VerticalScroll(RectTransform area, float scrollbarGap)
        {
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.1f;
            scroll.inertia = true;
            scroll.decelerationRate = 0.135f;
            scroll.scrollSensitivity = 25f;

            var viewport = Node("Viewport", area);
            Stretch(viewport, 0, scrollbarGap, 0, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = Color.clear;          // catches drags in the gaps between items

            var content = Node("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;

            var bar = Node("Scrollbar", area);
            bar.anchorMin = new Vector2(1, 0);
            bar.anchorMax = new Vector2(1, 1);
            bar.pivot = new Vector2(1, 0.5f);
            bar.sizeDelta = new Vector2(4, 0);
            bar.anchoredPosition = Vector2.zero;
            var track = bar.gameObject.AddComponent<Image>();
            track.sprite = Fill;
            track.type = Image.Type.Sliced;
            track.color = Alpha(Border, 0.5f);
            var slide = Node("Sliding", bar);
            Stretch(slide);
            var handle = Img(slide, "Handle", Fill, Alpha(Cyan, 0.75f), true);
            Stretch(handle.rectTransform);
            var sb = bar.gameObject.AddComponent<Scrollbar>();
            sb.handleRect = handle.rectTransform;
            sb.targetGraphic = handle;
            sb.direction = Scrollbar.Direction.BottomToTop;

            scroll.viewport = viewport;
            scroll.content = content;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        /// <summary>A soft neon glow around a text.</summary>
        public static void GlowText(Text t, Color c)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = Alpha(c, 0.2f);
            o.effectDistance = new Vector2(1.5f, -1.5f);
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = Alpha(c, 0.25f);
            s.effectDistance = new Vector2(0f, 0f);
        }

        /// <summary>Recolours a text's glow (GlowText), e.g. to match a mystery box effect.</summary>
        public static void SetGlow(Text t, Color c)
        {
            foreach (var sh in t.GetComponents<Shadow>()) sh.effectColor = Alpha(c, 0.25f);   // Outline is a Shadow too
        }

        /// <summary>Back arrow + screen title in the top-left corner.</summary>
        public static Button BackHeader(RectTransform parent, string title, UnityEngine.Events.UnityAction onBack)
        {
            var back = IconButton(parent, "Back", TopLeft, TopLeft, new Vector2(24, -20), 48f, Sfx.Back);
            IconBack(back.transform, TextColor);
            back.onClick.AddListener(onBack);
            Label(parent, title, Display, 28, TextColor, TextAnchor.MiddleLeft, TopLeft, TopLeft, new Vector2(88, -20), new Vector2(520, 48));
            return back;
        }

        /// <summary>The small X in the top-right corner of the match and practice HUD.</summary>
        public static Button LeaveButton(RectTransform parent, string name, UnityEngine.Events.UnityAction onLeave)
        {
            var leave = IconButton(parent, name, TopRight, TopRight, new Vector2(-20, -14), 40, Sfx.Back);
            IconClose(leave.transform, Muted, 14);
            leave.onClick.AddListener(onLeave);
            return leave;
        }

        /// <summary>The MJ ARENA logo: running stickman, "MJ" in cyan, "ARENA" in white with a magenta glow.</summary>
        public static void Logo(RectTransform parent, Vector2 pos, float scale)
        {
            var logo = Node("Logo", parent);
            Place(logo, MidLeft, MidLeft, pos, new Vector2(340, 140) * scale);
            var man = Stickman(logo, Cyan, 120 * scale, true);
            Place(man, MidLeft, MidLeft, new Vector2(0, 0), new Vector2(96, 120) * scale);
            var mj = Label(logo, "MJ", Display, Mathf.RoundToInt(64 * scale), Cyan, TextAnchor.LowerLeft,
                MidLeft, MidLeft, new Vector2(112, 22) * scale, new Vector2(220, 70) * scale);
            GlowText(mj, Cyan);
            var arena = Label(logo, "ARENA", Display, Mathf.RoundToInt(44 * scale), Color.white, TextAnchor.UpperLeft,
                MidLeft, MidLeft, new Vector2(112, -30) * scale, new Vector2(240, 54) * scale);
            GlowText(arena, Magenta);
        }

        /// <summary>[ - ]  value  [ + ] row. Returns the value label.</summary>
        public static Text Stepper(RectTransform parent, Vector2 pos, float width, System.Action<int> onStep)
        {
            var minus = Button(parent, "-", ButtonStyle.Ghost, 24, TopLeft, TopLeft, pos, new Vector2(48, 48));
            minus.name = "Minus";
            minus.onClick.AddListener(() => onStep(-1));
            var plus = Button(parent, "+", ButtonStyle.Ghost, 24, TopLeft, TopLeft, pos + new Vector2(width - 48, 0), new Vector2(48, 48));
            plus.name = "Plus";
            plus.onClick.AddListener(() => onStep(1));
            var box = Box(parent, "Value", Alpha(Bg, 0.6f), Border);
            Place(box, TopLeft, TopLeft, pos + new Vector2(56, 0), new Vector2(width - 112, 48));
            var value = Label(box, "", Display, 22, Cyan, TextAnchor.MiddleCenter);
            Stretch(value.rectTransform);
            return value;
        }

        /// <summary>One of a pair of toggle buttons (PUBLIC / PRIVATE): lit cyan when on.</summary>
        public static void SetToggle(Button b, bool on)
        {
            SetBoxColors((RectTransform)b.transform, on ? Alpha(Cyan, 0.12f) : Surface, on ? Cyan : Border, 0f);
            SetColor(LabelOf(b), on ? Cyan : Muted);
        }

        /// <summary>Big centred countdown: a caption above the number. Returns the root (to show / hide).</summary>
        public static RectTransform Countdown(RectTransform parent, string caption, out Text captionText, out Text number)
        {
            var root = Node("Countdown", parent);
            Stretch(root);
            captionText = Label(root, caption, Display, 18, Muted, TextAnchor.MiddleCenter, Center, Center, new Vector2(0, 74), new Vector2(400, 26));
            number = Label(root, "3", Display, 96, Cyan, TextAnchor.MiddleCenter, Center, Center, Vector2.zero, new Vector2(300, 120));
            GlowText(number, Cyan);
            return root;
        }

        /// <summary>HUD distance in the top-left corner: the big number and a small line under it.</summary>
        public static void HudDistance(RectTransform parent, out Text big, out Text small)
        {
            big = Label(parent, "0 m", Display, 28, Color.white, TextAnchor.MiddleLeft, TopLeft, TopLeft, new Vector2(24, -14), new Vector2(300, 40));
            small = Label(parent, "", Body, 14, Muted, TextAnchor.MiddleLeft, TopLeft, TopLeft, new Vector2(26, -52), new Vector2(300, 20));
        }

        /// <summary>"850 m" below a kilometre, "1.24 km" from there on.</summary>
        public static string FormatDistance(float meters)
        {
            meters = Mathf.Max(0f, meters);
            if (meters < 1000f) return Mathf.FloorToInt(meters) + " m";
            return (Mathf.Floor(meters / 10f) / 100f).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " km";
        }

        /// <summary>A run time: "42.3 s", or "1:05.4" from a minute on.</summary>
        public static string FormatTime(float seconds)
        {
            seconds = Mathf.Max(0f, seconds);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (seconds < 60f) return seconds.ToString("0.0", inv) + " s";
            int min = Mathf.FloorToInt(seconds / 60f);
            return min + ":" + (seconds - min * 60f).ToString("00.0", inv);
        }

        /// <summary>What FormatDistance shows, as a number: the text only needs redoing when this changes.</summary>
        public static int DistanceKey(float meters)
        {
            meters = Mathf.Max(0f, meters);
            return meters < 1000f ? Mathf.FloorToInt(meters) : 1000 + Mathf.FloorToInt(meters / 10f);
        }

        /// <summary>Name label that floats above a runner (readable on any background).</summary>
        public static Text NameTag(RectTransform parent)
        {
            var t = Label(parent, "", BodyBold, 14, Color.white, TextAnchor.MiddleCenter, BottomLeft, Center, Vector2.zero, new Vector2(160, 20));
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(1.2f, -1.2f);
            t.gameObject.SetActive(false);
            return t;
        }

        /// <summary>Moves a name tag above a world position. False if it is off screen / behind the camera.</summary>
        public static bool PlaceAbove(Text tag, Camera cam, Vector3 runnerPos, float gravityDir = 1f)
        {
            Vector3 sp = cam.WorldToScreenPoint(runnerPos + Vector3.up * 1.4f * gravityDir);
            Vector2 local;
            var space = (RectTransform)tag.rectTransform.parent;
            if (sp.z <= 0 || !RectTransformUtility.ScreenPointToLocalPointInRectangle(space, sp, null, out local)) return false;
            tag.rectTransform.anchorMin = tag.rectTransform.anchorMax = Center;
            tag.rectTransform.anchoredPosition = local;
            return true;
        }

        /// <summary>Shows or hides a UI object only when that changes.</summary>
        public static void SetShown(Component c, bool shown)
        {
            if (c != null && c.gameObject.activeSelf != shown) c.gameObject.SetActive(shown);
        }
    }
}
