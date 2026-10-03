using UnityEngine;

namespace MJArena
{
    /// <summary>Launches the runner high into the air (used in front of walls that are too tall to jump).</summary>
    public class JumpPad : MonoBehaviour
    {
        public float launchVelocity = 22f;
        Transform arrows;
        float pulse;

        void Awake() { arrows = transform.Find("Arrows"); }

        public void Fired() { pulse = 1f; }

        void Update()
        {
            if (arrows == null) return;
            pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime * 4f);
            float bob = Mathf.Sin(Time.time * 6f) * 0.06f + pulse * 0.25f;
            arrows.localPosition = new Vector3(0f, bob, 0f);
        }
    }
}
