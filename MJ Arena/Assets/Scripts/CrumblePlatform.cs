using System.Collections.Generic;
using UnityEngine;

namespace MJArena
{
    /// <summary>
    /// Floating platform that shakes and falls a moment after a runner lands on it.
    /// Works per runner: it gives way under whoever stood on it (bots too), but only
    /// your own runner (or the player you watch) makes it visibly fall.
    /// </summary>
    public class CrumblePlatform : TrackSwitch
    {
        public float delay = 0.6f;
        Collider2D col;
        readonly List<Transform> visuals = new List<Transform>();
        readonly List<Vector3> visualHome = new List<Vector3>();
        readonly List<KeyValuePair<RunnerController, float>> pending = new List<KeyValuePair<RunnerController, float>>();
        float touchedAt = -1f, fallSpeed, fallOffset;
        bool falling;

        protected override void Awake()
        {
            base.Awake();
            triggeredByTouch = false;
            col = GetComponent<Collider2D>();
            foreach (Transform t in transform) { visuals.Add(t); visualHome.Add(t.localPosition); }
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            var r = c.collider.GetComponent<RunnerController>();
            if (r == null || r.HasTriggered(Id)) return;
            for (int i = 0; i < c.contactCount; i++)
                if (Mathf.Abs(c.GetContact(i).normal.y) > 0.5f) { TriggerBy(r); return; }   // standing on it (or under it upside down)
        }

        protected override void OnRunnerTriggered(RunnerController r)
        {
            pending.Add(new KeyValuePair<RunnerController, float>(r, Time.time));
        }

        protected override void OnRunnerReset(RunnerController r)
        {
            for (int i = pending.Count - 1; i >= 0; i--) if (pending[i].Key == r) pending.RemoveAt(i);
            if (r.Collider != null && col != null) Physics2D.IgnoreCollision(r.Collider, col, false);   // solid again for them
        }

        protected override void Apply(bool on)
        {
            if (on) { touchedAt = Time.time; falling = false; fallSpeed = 0f; fallOffset = 0f; return; }
            touchedAt = -1f; falling = false; fallSpeed = 0f; fallOffset = 0f;
            SetVisualOffset(Vector3.zero, true);
        }

        void SetVisualOffset(Vector3 off, bool show)
        {
            for (int i = 0; i < visuals.Count; i++)
            {
                if (visuals[i] == null) continue;
                visuals[i].localPosition = visualHome[i] + off;
                if (visuals[i].gameObject.activeSelf != show) visuals[i].gameObject.SetActive(show);
            }
        }

        protected override void Tick()
        {
            // the platform gives way under each runner on its own timer
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (Time.time - pending[i].Value < delay) continue;
                var r = pending[i].Key;
                if (r != null && r.Collider != null && col != null) Physics2D.IgnoreCollision(r.Collider, col, true);
                pending.RemoveAt(i);
            }

            // visuals (own runner / watched player)
            if (touchedAt < 0f) return;
            float t = Time.time - touchedAt;
            if (!falling)
            {
                SetVisualOffset(new Vector3(Mathf.Sin(t * 70f) * 0.05f, Mathf.Sin(t * 53f) * 0.03f, 0f), true);
                if (t >= delay) { falling = true; SetVisualOffset(Vector3.zero, true); }
                return;
            }
            if (fallOffset < -15f) { SetVisualOffset(Vector3.zero, false); return; }
            fallSpeed += 30f * Time.deltaTime;
            fallOffset -= fallSpeed * Time.deltaTime;
            SetVisualOffset(new Vector3(0f, fallOffset, 0f), true);
        }
    }
}
