using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>Helpers that draw the neon look from code (lines + dark fills).</summary>
    public static class NeonDraw
    {
        static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        static Sprite whiteSprite;

        public static Color Hdr(Color c, float intensity)
        {
            return Hdr(c, intensity, 1f);
        }

        public static Color Hdr(Color c, float intensity, float alpha)
        {
            return new Color(c.r * intensity, c.g * intensity, c.b * intensity, alpha);
        }

        public static Material GetMaterial(Color color)
        {
            Material m;
            if (materials.TryGetValue(color, out m) && m != null) return m;
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            m = new Material(shader) { color = color };
            materials[color] = m;
            return m;
        }

        public static Sprite WhiteSprite
        {
            get
            {
                if (whiteSprite == null)
                {
                    var tex = new Texture2D(4, 4);
                    var px = new Color[16];
                    for (int i = 0; i < px.Length; i++) px[i] = Color.white;
                    tex.SetPixels(px);
                    tex.Apply();
                    tex.filterMode = FilterMode.Point;
                    whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                }
                return whiteSprite;
            }
        }

        public static LineRenderer Line(Transform parent, string name, Color color, float width, bool loop, Vector3[] points, int order = 10)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = GetMaterial(color);
            lr.useWorldSpace = false;
            lr.loop = loop;
            lr.widthMultiplier = width;
            lr.numCapVertices = 3;
            lr.numCornerVertices = 3;
            lr.startColor = Color.white;
            lr.endColor = Color.white;
            lr.sortingOrder = order;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = points.Length;
            lr.SetPositions(points);
            return lr;
        }

        public static SpriteRenderer Fill(Transform parent, string name, Vector2 localCenter, Vector2 size, Color color, int order = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = WhiteSprite;
            sr.sharedMaterial = GetMaterial(Color.white);
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        public static Vector3[] RectPoints(Vector2 c, Vector2 s)
        {
            float hx = s.x * 0.5f, hy = s.y * 0.5f;
            return new[]
            {
                new Vector3(c.x - hx, c.y - hy), new Vector3(c.x - hx, c.y + hy),
                new Vector3(c.x + hx, c.y + hy), new Vector3(c.x + hx, c.y - hy)
            };
        }

        public static Vector3[] CirclePoints(Vector2 c, float r, int segments = 16)
        {
            return CirclePoints(c, r, new Vector3[segments]);
        }

        /// <summary>Fills an existing array (no allocation: for shapes redrawn every frame).</summary>
        public static Vector3[] CirclePoints(Vector2 c, float r, Vector3[] pts)
        {
            int segments = pts.Length;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                pts[i] = new Vector3(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r);
            }
            return pts;
        }
    }
}
