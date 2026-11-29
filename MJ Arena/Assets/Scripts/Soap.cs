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
        /// <summary>Its SOAP style (the thrower's): a bar of soap, a banana peel, ...</summary>
        public int Style { get; private set; }
        /// <summary>What a runner on this machine last slipped on ("YELLOW BANANA"), for the message.</summary>
        public static string LastSlipName = "PINK SOAP";
        /// <summary>The runner who threw it (on its own machine; null elsewhere online). Safe on its own soap.</summary>
        public RunnerController Owner { get; private set; }
        Transform body;

        static readonly Color Green = new Color(0.45f, 1f, 0.45f);

        /// <summary>Throws a bar of soap from `from` onto the ground at this track distance (null if there's no ground).</summary>
        public static Soap Spawn(LevelGenerator level, float distance, int id, RunnerController owner, Vector3 from, int style = 0)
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
            s.Style = style;
            // yours is green (you're safe on it), everyone else sees it in its own colours
            bool mine = owner != null && owner.isLocalPlayer;
            Color c = mine ? Green : Cosmetics.ColorOf(CosmeticSlot.Soap, style);

            s.body = new GameObject("Body").transform;
            s.body.SetParent(go.transform, false);
            s.body.localScale = new Vector3(1.5f, 1.5f, 1f);   // drawn bigger than it is, so you see it coming
            EffectSkins.DrawSoap(s.body, style, mine ? Green : (Color?)null);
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
            if (r.isLocalPlayer) LastSlipName = Cosmetics.StyleName(CosmeticSlot.Soap, Style);
            if (Cosmetics.IsSpartan(CosmeticSlot.Soap, Style))
            {
                Particles.Burst(transform.position + Vector3.up * 0.15f, Cosmetics.HotGold, 12, 5f, 0.12f, 0.4f, Particles.Tex.Spark, 0.5f);   // metal on stone
                AudioManager.Play(Sfx.SpSlip, r.isLocalPlayer ? 0.9f : 0.5f);
            }
            if (Stepped != null) Stepped(Id);
            CountHit();
            Pop();
            return true;
        }

        /// <summary>Someone (maybe on another machine) stepped on soap with this id: it's gone.</summary>
        public static void Remove(int id)
        {
            var s = Find(id);
            if (s == null) return;
            s.Used = true;
            s.CountHit();   // online a rival's machine says they stepped on it: if it's ours, that's our hit
            s.Pop();
        }

        /// <summary>Statistics: a rival stepped on soap the local player threw (once per soap - it's gone after).</summary>
        void CountHit()
        {
            if (Owner == null || !Owner.isLocalPlayer || !PlayerStats.Counting) return;
            PlayerStats.Mine.soapHits++;
            PlayerStats.Changed();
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
                    // its thrower's runner doesn't touch it at all: no trigger, no contact (developer 2026-11-29:
                    // running over your own soap felt bumpy and grabbed boxes by accident)
                    if (Owner != null)
                        foreach (var oc in Owner.GetComponentsInChildren<Collider2D>(true)) Physics2D.IgnoreCollision(col, oc, true);
                    Explosion.Spawn(landAt + Vector3.up * 0.2f, color, 0.9f, 0.3f);
                    if (Cosmetics.IsDarkMage(CosmeticSlot.Soap, Style)) AudioManager.Play(Sfx.DmPages, 0.7f);   // the spell book lands, pages flipping
                    else if (Cosmetics.IsSpartan(CosmeticSlot.Soap, Style)) AudioManager.Play(Sfx.SpSoapDrop, 0.7f);   // a shield clattering flat
                }
                return;
            }
            // a slow wobble so it catches the eye
            body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 3f + X) * 4f);
        }
    }
}
