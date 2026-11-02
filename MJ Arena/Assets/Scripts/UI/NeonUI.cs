using UnityEngine;
using UnityEngine.UI;

namespace MJArena.UI
{
    public enum ButtonStyle { Primary, Secondary, Ghost }

    /// <summary>
    /// Builds the neon menu look (from the agreed mockup) out of plain Unity UI pieces.
    /// Everything is generated in code: rounded panels, glow, icons.
    /// </summary>
    public static partial class NeonUI
    {
        public static readonly Color Bg = Hex("0A0A14");
        public static readonly Color Surface = Hex("12121F");
        public static readonly Color Border = Hex("2E2E4D");
        public static readonly Color Chip = Hex("1E1E33");
        public static readonly Color Cyan = Hex("22E5FF");
        public static readonly Color Magenta = Hex("FF3DA8");
        public static readonly Color Yellow = Hex("FFD23D");
        public static readonly Color Lime = Hex("8CFF4D");
        public static readonly Color Muted = Hex("9A9AB8");
        public static readonly Color TextColor = Hex("E8E8F5");
        public static readonly Color Dark = Hex("04121A");

        public static Color Hex(string hex)
        {
            Color c;
            ColorUtility.TryParseHtmlString("#" + hex, out c);
            return c;
        }

        public static Color Alpha(Color c, float a) { c.a = a; return c; }

        // ---------- fonts ----------

        static Font display, body, bodyBold;
        public static Font Display { get { if (display == null) display = LoadFont("Fonts/RussoOne-Regular"); return display; } }
        public static Font Body { get { if (body == null) body = LoadFont("Fonts/ChakraPetch-Medium"); return body; } }
        public static Font BodyBold { get { if (bodyBold == null) bodyBold = LoadFont("Fonts/ChakraPetch-Bold"); return bodyBold; } }

        static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ---------- generated sprites ----------

        static Sprite fill, ring, glow, circle, circleRing;
        public static Sprite Fill { get { if (fill == null) fill = MakeRounded(64, 12f, 0f, true); return fill; } }
        public static Sprite Ring { get { if (ring == null) ring = MakeRounded(64, 12f, 2f, true); return ring; } }
        public static Sprite Circle { get { if (circle == null) circle = MakeRounded(64, 32f, 0f, false); return circle; } }
        public static Sprite CircleRing { get { if (circleRing == null) circleRing = MakeRounded(64, 32f, 5f, false); return circleRing; } }
        public static Sprite Glow { get { if (glow == null) glow = MakeGlow(); return glow; } }

        static float SdRoundRect(float x, float y, float size, float r)
        {
            float half = size * 0.5f;
            float qx = Mathf.Abs(x - half) - (half - r);
            float qy = Mathf.Abs(y - half) - (half - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static Sprite MakeRounded(int size, float radius, float stroke, bool sliced)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = SdRoundRect(x + 0.5f, y + 0.5f, size, radius);
                    float a = Mathf.Clamp01(0.5f - d);
                    if (stroke > 0f) a *= Mathf.Clamp01(0.5f + d + stroke);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            float b = sliced ? radius + 2f : 0f;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite MakeGlow()
        {
            const int size = 128;
            const float inset = 44f, radius = 12f, spread = 13f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = SdRoundRect(x + 0.5f, y + 0.5f, size, radius + inset) + 0f;
                    // distance measured from the inner (button) edge
                    float dd = d + inset;
                    float a = dd <= 0f ? 1f : Mathf.Exp(-(dd * dd) / (2f * spread * spread));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            float b = inset + radius + 2f;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        // ---------- layout helpers ----------

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>anchor/pivot in 0..1, position and size in reference pixels (844×390 design).</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0, float right = 0, float top = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static readonly Vector2 TopLeft = new Vector2(0, 1), TopRight = new Vector2(1, 1), TopCenter = new Vector2(0.5f, 1);
        public static readonly Vector2 MidLeft = new Vector2(0, 0.5f), MidRight = new Vector2(1, 0.5f), Center = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 BottomLeft = new Vector2(0, 0), BottomRight = new Vector2(1, 0), BottomCenter = new Vector2(0.5f, 0);

        // ---------- building blocks ----------

        public static Image Img(Transform parent, string name, Sprite sprite, Color color, bool sliced)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Rounded panel with optional border and outer glow. Returns the container; add content to it.</summary>
        public static RectTransform Box(Transform parent, string name, Color fillColor, Color borderColor, float glowAlpha = 0f, Color? glowColor = null)
        {
            var rt = Node(name, parent);
            var parts = rt.gameObject.AddComponent<NeonBox>();
            if (glowAlpha > 0f)
            {
                parts.glow = Img(rt, "Glow", Glow, Alpha(glowColor ?? borderColor, glowAlpha), true);
                Stretch(parts.glow.rectTransform, -44, -44, -44, -44);
            }
            parts.fill = Img(rt, "Fill", Fill, fillColor, true);
            Stretch(parts.fill.rectTransform);
            parts.fill.raycastTarget = true;
            if (borderColor.a > 0f)
            {
                parts.border = Img(rt, "Border", Ring, borderColor, true);
                Stretch(parts.border.rectTransform);
            }
            return rt;
        }

        public static void SetBoxColors(RectTransform box, Color fillColor, Color borderColor, float glowAlpha)
        {
            var parts = box.GetComponent<NeonBox>();
            if (parts == null) return;
            SetColor(parts.fill, fillColor);
            SetColor(parts.border, borderColor);
            SetColor(parts.glow, Alpha(borderColor.a > 0f ? borderColor : fillColor, glowAlpha));
        }

        /// <summary>Sets a colour only when it changed (menus restyle every frame; this avoids needless UI rebuilds).</summary>
        public static void SetColor(Graphic g, Color c)
        {
            if (g != null && g.color != c) g.color = c;
        }

        /// <summary>Sets a text only when it changed.</summary>
        public static void SetText(Text t, string text)
        {
            if (t != null && t.text != text) t.text = text;
        }

        public static Text Label(Transform parent, string text, Font font, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var rt = Node("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.text = text;
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;
            return t;
        }

        public static Text Label(Transform parent, string text, Font font, int size, Color color, TextAnchor align,
                                 Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 boxSize)
        {
            var t = Label(parent, text, font, size, color, align);
            Place(t.rectTransform, anchor, pivot, pos, boxSize);
            return t;
        }

        public static Button Button(Transform parent, string text, ButtonStyle style, int fontSize, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
                                    Sfx clickSound = Sfx.Click)
        {
            Color fillC, borderC, textC;
            float glowA;
            StyleColors(style, out fillC, out borderC, out textC, out glowA);
            var box = Box(parent, "Button " + text, fillC, borderC, glowA, style == ButtonStyle.Primary ? Cyan : (Color?)null);
            Place(box, anchor, pivot, pos, size);
            box.gameObject.AddComponent<CanvasGroup>();
            var btn = box.gameObject.AddComponent<Button>();
            var parts = box.GetComponent<NeonBox>();
            btn.targetGraphic = parts.fill;
            btn.onClick.AddListener(() => AudioManager.Play(clickSound));
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            if (!string.IsNullOrEmpty(text))
            {
                var t = Label(box, text, Display, fontSize, textC, TextAnchor.MiddleCenter);
                t.name = "Label";
                Stretch(t.rectTransform, 6, 6, 0, 0);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                parts.label = t;
            }
            return btn;
        }

        public static void StyleColors(ButtonStyle style, out Color fillC, out Color borderC, out Color textC, out float glowA)
        {
            switch (style)
            {
                case ButtonStyle.Primary:
                    fillC = Cyan; borderC = Color.clear; textC = Dark; glowA = 0.4f; break;
                case ButtonStyle.Secondary:
                    fillC = Alpha(Surface, 0.6f); borderC = Magenta; textC = Magenta; glowA = 0.22f; break;
                default:
                    fillC = Surface; borderC = Border; textC = TextColor; glowA = 0f; break;
            }
        }

        public static void SetStyle(Button b, ButtonStyle style)
        {
            Color fillC, borderC, textC;
            float glowA;
            StyleColors(style, out fillC, out borderC, out textC, out glowA);
            var parts = b.GetComponent<NeonBox>();
            if (parts == null) return;
            SetColor(parts.fill, fillC);
            if (parts.border == null && borderC.a > 0f)
            {
                parts.border = Img(b.transform, "Border", Ring, borderC, true);
                Stretch(parts.border.rectTransform);
                parts.border.transform.SetSiblingIndex(parts.fill != null ? parts.fill.transform.GetSiblingIndex() + 1 : 0);
            }
            else SetColor(parts.border, borderC);
            SetColor(parts.glow, Alpha(style == ButtonStyle.Primary ? Cyan : borderC, glowA));
            SetColor(parts.label, textC);
        }

        /// <summary>The button's text (null for icon buttons).</summary>
        public static Text LabelOf(Button b)
        {
            var parts = b.GetComponent<NeonBox>();
            return parts != null ? parts.label : null;
        }

        public static void SetText(Button b, string text)
        {
            SetText(LabelOf(b), text);
        }

        public static void SetEnabled(Button b, bool enabled)
        {
            if (b.interactable != enabled) b.interactable = enabled;
            var cg = b.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = enabled ? 1f : 0.35f;
        }

        /// <summary>Square icon button (back, settings, close…). Draw the icon into the returned button.</summary>
        public static Button IconButton(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, float size = 48f,
                                        Sfx clickSound = Sfx.Click)
        {
            var b = Button(parent, "", ButtonStyle.Ghost, 16, anchor, pivot, pos, new Vector2(size, size), clickSound);
            b.name = name;
            return b;
        }

        public static InputField Input(Transform parent, string placeholder, int limit, Font font, int size, TextAnchor align,
                                       Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 boxSize)
        {
            var box = Box(parent, "Input", Bg, Border);
            Place(box, anchor, pivot, pos, boxSize);
            var fillImg = box.GetComponent<NeonBox>().fill;

            var text = Label(box, "", font, size, TextColor, align);
            text.name = "Text";
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Stretch(text.rectTransform, 16, 16, 0, 0);
            text.supportRichText = false;

            var ph = Label(box, placeholder, Body, Mathf.RoundToInt(size * 0.8f), Muted, align);
            ph.name = "Placeholder";
            ph.fontStyle = FontStyle.Normal;
            Stretch(ph.rectTransform, 16, 16, 0, 0);

            var field = box.gameObject.AddComponent<InputField>();
            field.targetGraphic = fillImg;
            field.textComponent = text;
            field.placeholder = ph;
            field.characterLimit = limit;
            field.customCaretColor = true;
            field.caretColor = Cyan;
            field.caretWidth = 2;
            field.selectionColor = Alpha(Cyan, 0.3f);
            field.lineType = InputField.LineType.SingleLine;
            var nav = field.navigation;
            nav.mode = Navigation.Mode.None;
            field.navigation = nav;
            box.gameObject.AddComponent<FocusRing>();
            return field;
        }

        // ---------- simple vector icons made of bars ----------

        public static Image Bar(Transform parent, Vector2 center, float length, float thickness, float angle, Color color)
        {
            var img = Img(parent, "Bar", Fill, color, true);
            img.pixelsPerUnitMultiplier = 12f / Mathf.Max(1f, thickness * 0.5f);
            var rt = img.rectTransform;
            Place(rt, Center, Center, center, new Vector2(length, thickness));
            rt.localRotation = Quaternion.Euler(0, 0, angle);
            return img;
        }

        public static void IconBack(Transform parent, Color color)
        {
            Bar(parent, new Vector2(-2, 4), 13, 3, 45, color);
            Bar(parent, new Vector2(-2, -4), 13, 3, -45, color);
        }

        public static void IconClose(Transform parent, Color color, float size = 18f)
        {
            Bar(parent, Vector2.zero, size, 3, 45, color);
            Bar(parent, Vector2.zero, size, 3, -45, color);
        }

        public static void IconGear(Transform parent, Color color)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Bar(parent, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 9f, 6, 5, i * 45f, color);
            }
            var ringImg = Img(parent, "Ring", CircleRing, color, false);
            Place(ringImg.rectTransform, Center, Center, Vector2.zero, new Vector2(18, 18));
        }

        public static void IconSearch(Transform parent, Vector2 center, Color color)
        {
            var r = Img(parent, "Lens", CircleRing, color, false);
            Place(r.rectTransform, Center, Center, center + new Vector2(-2, 2), new Vector2(13, 13));
            Bar(parent, center + new Vector2(5, -5), 7, 2.5f, -45, color);
        }

        /// <summary>A little stickman made of bars (logo and player avatars).</summary>
        public static RectTransform Stickman(Transform parent, Color color, float height, bool running)
        {
            var root = Node("Stickman", parent);
            Place(root, Center, Center, Vector2.zero, new Vector2(height * 0.8f, height));
            float s = height / 70f, t = Mathf.Max(2f, 4.5f * s);
            System.Action<Vector2, Vector2, float, Color> bar = (a, b, th, c) =>
            {
                Vector2 pa = new Vector2(a.x - 30, 35 - a.y) * s, pb = new Vector2(b.x - 30, 35 - b.y) * s;
                Vector2 d = pb - pa;
                Bar(root, (pa + pb) * 0.5f, d.magnitude + th, th, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, c);
            };
            System.Action<Vector2, Vector2> line = (a, b) => bar(a, b, t, color);
            // the head: a ring of short bars as thick as the limbs (a thin ring sprite looked weak next to them)
            System.Action<Vector2, float> head = (c, r) =>
            {
                const int n = 14;
                for (int i = 0; i < n; i++)
                {
                    float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                    bar(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, t * 0.9f, color);
                }
            };
            if (running)
            {
                // leaning into the run: front arm thrown up-forward, back arm back, front leg stepping down, back leg kicked up
                head(new Vector2(41, 12), 6.5f);
                line(new Vector2(37, 21), new Vector2(26, 40));
                line(new Vector2(34, 26), new Vector2(44, 23)); line(new Vector2(44, 23), new Vector2(52, 13));
                line(new Vector2(34, 26), new Vector2(22, 31)); line(new Vector2(22, 31), new Vector2(14, 26));
                line(new Vector2(26, 40), new Vector2(38, 47)); line(new Vector2(38, 47), new Vector2(40, 63));
                line(new Vector2(26, 40), new Vector2(16, 51)); line(new Vector2(16, 51), new Vector2(4, 46));
                // three magenta speed lines behind, thinner than the limbs
                bar(new Vector2(-6, 24), new Vector2(6, 24), t * 0.55f, Magenta);
                bar(new Vector2(-10, 32), new Vector2(8, 32), t * 0.55f, Magenta);
                bar(new Vector2(-6, 40), new Vector2(10, 40), t * 0.55f, Magenta);
            }
            else
            {
                head(new Vector2(30, 12), 7f);
                line(new Vector2(30, 20), new Vector2(30, 44));
                line(new Vector2(30, 28), new Vector2(16, 38)); line(new Vector2(30, 28), new Vector2(44, 38));
                line(new Vector2(30, 44), new Vector2(20, 64)); line(new Vector2(30, 44), new Vector2(40, 64));
            }
            return root;
        }
    }

    /// <summary>The parts of a NeonUI.Box / Button, so code can restyle them without looking children up by name.</summary>
    public class NeonBox : MonoBehaviour
    {
        public Image fill, border, glow;
        public Text label;   // buttons with text only
    }

    /// <summary>Lights the input border cyan while typing.</summary>
    public class FocusRing : MonoBehaviour
    {
        InputField field;
        Image border;
        bool last;

        void Awake()
        {
            field = GetComponent<InputField>();
            var parts = GetComponent<NeonBox>();
            if (parts != null) border = parts.border;
        }

        void Update()
        {
            bool focused = field != null && field.isFocused;
            if (focused == last || border == null) return;
            last = focused;
            border.color = focused ? NeonUI.Cyan : NeonUI.Border;
        }
    }
}
