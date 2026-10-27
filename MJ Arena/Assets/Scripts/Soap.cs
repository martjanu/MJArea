using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// PINK SOAP (a sprint box): a bar of soap thrown onto the track 50 m ahead of the runner who opened the
    /// box. The first rival to step on it slips (1 s on the ground) and it's gone; jumping over it is safe.
    /// Its thrower never slips on it and sees it green; everyone else sees it pink. Everyone sees it fly
    /// there in an arc; it only works once it has landed (run onto it or land on it - in the air it's harmless).
    /// Online every player has a copy at the same spot (sent by NetPlayer.RPC_DropSoap); whoever steps on
    /// it reports that, and every copy disappears.
    /// </summary>
    public class Soap : MonoBehaviour
    {
        public static readonly List<Soap> All = new List<Soap>();
        /// <summary>A runner on this machine stepped on soap with this id (online: tell everyone).</summary>
        public static System.Action<int> Stepped;

        public int Id { get; private set; }
        public bool Used { get; private set; }
        /// <summary>On the ground (in flight it can't be stepped on).</summary>
        public bool Landed { get; private set; }
        Color color;
        Vector3 flyFrom, landAt;
        float flyAge;
        BoxCollider2D col;
        readonly HashSet<RunnerController> landedOn = new HashSet<RunnerController>();
        const float FlightSeconds = 0.75f, ArcHeight = 4f;
        public float X { get { return transform.position.x; } }
        /// <summary>The runner who threw it (on its own machine; null elsewhere online). Safe on its own soap.</summary>
        public RunnerController Owner { get; private set; }
        Transform body;

        static readonly Color Pink = new Color(1f, 0.55f, 0.85f), Green = new Color(0.45f, 1f, 0.45f);

        /// <summary>Throws a bar of soap from `from` onto the ground at this track distance (null if there's no ground).</summary>
        public static Soap Spawn(LevelGenerator level, float distance, int id, RunnerController owner, Vector3 from)
        {
            if (level == null || Find(id) != null) return null;
            float x = level.XOf(distance);
            float top = level.GroundTopAt(x);
            if (float.IsNaN(top)) return null;   // over a gap: it falls away

            var go = new GameObject("Soap");
            go.transform.SetParent(level.transform, false);
            var s = go.AddComponent<Soap>();
            s.landAt = new Vector3(x, top, 0f);
            s.flyFrom = from + Vector3.up * 0.8f;   // out of the thrower's hand
            go.transform.position = s.flyFrom;
            s.Id = id;
            s.Owner = owner;
            // yours is green (you're safe on it), everyone else's is pink
            Color c = owner != null && owner.isLocalPlayer ? Green : Pink;

            s.body = new GameObject("Body").transform;
            s.body.SetParent(go.transform, false);
            s.body.localScale = new Vector3(1.5f, 1.5f, 1f);   // drawn bigger than it is, so you see it coming
            NeonDraw.Fill(s.body, "Fill", new Vector2(0f, 0.12f), new Vector2(0.62f, 0.22f), new Color(c.r, c.g, c.b, 0.55f), 12);
            NeonDraw.Line(s.body, "Edge", NeonDraw.Hdr(c, 2.4f), 0.05f, true, NeonDraw.RectPoints(new Vector2(0f, 0.12f), new Vector2(0.62f, 0.22f)), 13);
            NeonDraw.Line(s.body, "Shine", NeonDraw.Hdr(Color.white, 1.6f, 0.8f), 0.03f, false,
                new[] { new Vector3(-0.2f, 0.17f), new Vector3(0.05f, 0.17f) }, 13);
            // a couple of bubbles on top
            NeonDraw.Line(s.body, "Bubble", NeonDraw.Hdr(c, 1.8f, 0.8f), 0.025f, true, NeonDraw.CirclePoints(new Vector2(0.12f, 0.32f), 0.06f, 10), 13);
            NeonDraw.Line(s.body, "Bubble2", NeonDraw.Hdr(c, 1.8f, 0.7f), 0.02f, true, NeonDraw.CirclePoints(new Vector2(-0.08f, 0.4f), 0.04f, 8), 13);
            s.color = c;

            // low and small: running into it means stepping on it, any jump clears it
            s.col = go.AddComponent<BoxCollider2D>();
            s.col.isTrigger = true;
            s.col.size = new Vector2(0.6f, 0.3f);
            s.col.offset = new Vector2(0f, 0.15f);
            s.col.enabled = false;   // switched on when it lands

            All.Add(s);
            return s;
        }

        public static Soap Find(int id)
        {
            foreach (var s in All) if (s != null && s.Id == id) return s;
            return null;
        }

        /// <summary>A runner touched it. True if they slip (the first rival only; its thrower runs over it safely).</summary>
        public bool TryStep(RunnerController r)
        {
            // only running or jumping onto it counts - not having it land on you
            if (Used || r == Owner || landedOn.Contains(r)) return false;
            Used = true;
            if (Stepped != null) Stepped(Id);
            Pop();
            return true;
        }

        /// <summary>Someone (maybe on another machine) stepped on soap with this id: it's gone.</summary>
        public static void Remove(int id)
        {
            var s = Find(id);
            if (s == null) return;
            s.Used = true;
            s.Pop();
        }

        void Pop()
        {
            All.Remove(this);
            Explosion.Spawn(transform.position + Vector3.up * 0.2f, color, 1.2f, 0.3f);
            Destroy(gameObject);
        }

        /// <summary>A new track: last run's soap goes.</summary>
        public static void ClearAll()
        {
            foreach (var s in All) if (s != null) Destroy(s.gameObject);
            All.Clear();
        }

        void OnDestroy() { All.Remove(this); }

        void Update()
        {
            if (body == null) return;
            if (!Landed)
            {
                // flying: an arc to where it lands, spinning
                flyAge += Time.deltaTime;
                float t = Mathf.Clamp01(flyAge / FlightSeconds);
                var p = Vector3.Lerp(flyFrom, landAt, t);
                p.y += ArcHeight * 4f * t * (1f - t);
                transform.position = p;
                body.localRotation = Quaternion.Euler(0f, 0f, -flyAge * 720f);
                if (t >= 1f)
                {
                    Landed = true;
                    transform.position = landAt;
                    // whoever it lands right on isn't caught by it (they'd need to step onto it)
                    foreach (var hit in Physics2D.OverlapBoxAll(landAt + Vector3.up * 0.15f, col.size, 0f))
                    {
                        var r = hit.GetComponentInParent<RunnerController>();
                        if (r != null) landedOn.Add(r);
                    }
                    col.enabled = true;
                    Explosion.Spawn(landAt + Vector3.up * 0.2f, color, 0.9f, 0.3f);
                }
                return;
            }
            // a slow wobble so it catches the eye
            body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 3f + X) * 4f);
        }
    }
}
