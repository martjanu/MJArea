using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    // Questions about the built track (ground height, free space, safe spots). They use only build-time data.
    public partial class LevelGenerator
    {
        /// <summary>Flat ground under cx with nothing solid, dangerous or interactive right around it.</summary>
        bool ClearSpot(float cx)
        {
            float top = GroundTopAt(cx);
            if (float.IsNaN(top)) return false;
            for (float dx = -0.5f; dx <= 1.5f; dx += 0.5f)
            {
                float t2 = GroundTopAt(cx + dx);
                if (float.IsNaN(t2) || Mathf.Abs(t2 - top) > 0.01f) return false;
            }
            return !BlockedAt(new Rect(cx - 0.7f, top + 0.05f, 2.4f, 2.6f));
        }

        /// <summary>Top of the ground under x (NaN over a gap). Computed from the pieces we built.</summary>
        public float GroundTopAt(float x, bool platformsToo = false)
        {
            float best = float.NaN;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var go = pieces[i].go;
                if (go == null) continue;
                if (go.name != "Ground" && !(platformsToo && go.name == "FloatingPlatform")) continue;
                var bc = go.GetComponent<BoxCollider2D>();
                if (bc == null) continue;
                Vector2 c = (Vector2)go.transform.position + bc.offset;
                if (x < c.x - bc.size.x * 0.5f || x > c.x + bc.size.x * 0.5f) continue;
                float top = c.y + bc.size.y * 0.5f;
                if (float.IsNaN(best) || top > best) best = top;
            }
            return best;
        }

        readonly List<Collider2D> colliderScratch = new List<Collider2D>();   // reused: BlockedAt runs hundreds of times per box

        /// <summary>Is anything solid, dangerous or moving inside this area?</summary>
        bool BlockedAt(Rect r, bool runnerPath = false)
        {
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var go = pieces[i].go;
                if (go == null || pieces[i].endX < r.xMin - 12f || pieces[i].x > r.xMax + 20f) continue;
                if (go.GetComponentInChildren<MovingPlatform>() != null)
                {
                    if (Mathf.Abs(pieces[i].x - r.center.x) < 6f) return true;
                    continue;
                }
                go.GetComponentsInChildren(true, colliderScratch);
                foreach (var col in colliderScratch)
                {
                    bool counts = !col.isTrigger || col.GetComponentInParent<Hazard>() != null
                                  || (!runnerPath && (col.GetComponentInParent<MysteryBox>() != null || col.GetComponentInParent<JumpOrb>() != null));
                    if (!counts) continue;
                    Rect cr;
                    var t = col.transform;
                    if (col is BoxCollider2D)
                    {
                        var b = (BoxCollider2D)col;
                        Vector2 c = t.TransformPoint(b.offset);
                        Vector2 sz = Vector2.Scale(b.size, new Vector2(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y)));
                        cr = new Rect(c - sz * 0.5f, sz);
                    }
                    else if (col is CircleCollider2D)
                    {
                        var cc = (CircleCollider2D)col;
                        Vector2 c = t.TransformPoint(cc.offset);
                        float rad = cc.GetComponentInParent<JumpOrb>() != null ? 0.6f : cc.radius * Mathf.Abs(t.lossyScale.x);
                        cr = new Rect(c.x - rad, c.y - rad, rad * 2f, rad * 2f);
                    }
                    else cr = new Rect(col.bounds.min, col.bounds.size);
                    if (cr.Overlaps(r)) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// A safe place to put a runner (teleport): flat ground, nothing around, searching forward
        /// from x for up to range meters. Returns the runner's centre position.
        /// </summary>
        public bool FindSafeSpot(float x, float range, out Vector3 spot)
        {
            spot = Vector3.zero;
            for (float cx = x; cx < x + range; cx += 0.5f)
            {
                float top = GroundTopAt(cx);
                if (float.IsNaN(top)) continue;
                bool flat = true;
                for (float dx = -1f; dx <= 3f; dx += 0.5f)
                {
                    float t2 = GroundTopAt(cx + dx);
                    if (float.IsNaN(t2) || Mathf.Abs(t2 - top) > 0.01f) { flat = false; break; }
                }
                if (!flat) continue;
                if (BlockedAt(new Rect(cx - 1f, top + 0.05f, 4.5f, 2.6f))) continue;
                spot = new Vector3(cx, top + 0.92f, 0f);
                return true;
            }
            return false;
        }
    }
}
