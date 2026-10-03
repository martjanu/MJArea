using UnityEngine;

namespace MJArena
{
    /// <summary>Moves back and forth around its origin (platforms, bobbing saws).</summary>
    public class MovingPlatform : MonoBehaviour
    {
        public Vector2 amplitude = new Vector2(0f, 1.2f);
        public float period = 2.5f;
        [Range(0f, 1f)] public float phase;

        Vector2 origin;
        Rigidbody2D body;
        bool initialized;

        public void Init(Vector2 originPosition, Vector2 amp, float periodSeconds, float phase01)
        {
            origin = originPosition;
            amplitude = amp;
            period = Mathf.Max(0.1f, periodSeconds);
            phase = phase01;
            initialized = true;
        }

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            if (!initialized) origin = transform.position;
        }

        /// <summary>Where this object will be at a given RunClock time (used by bots to time jumps).</summary>
        public Vector2 PositionAt(float runClockTime)
        {
            float t = Mathf.Sin((runClockTime / period + phase) * Mathf.PI * 2f);
            return origin + amplitude * t;
        }

        void FixedUpdate()
        {
            float t = Mathf.Sin((RunClock.Now / period + phase) * Mathf.PI * 2f);
            Vector2 p = origin + amplitude * t;
            if (body != null) body.MovePosition(p);
            else transform.position = p;
        }
    }
}
