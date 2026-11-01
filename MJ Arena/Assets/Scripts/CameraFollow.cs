using UnityEngine;

namespace MJArena
{
    /// <summary>Keeps the runner on the left third of the screen and smoothly follows height.</summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        [Tooltip("How far ahead of the runner the camera looks.")]
        public float xOffset = 6f;
        public float yOffset = 1.5f;
        public float ySmoothTime = 0.3f;
        public float orthographicSize = 6.5f;

        float yVelocity;

        void Start()
        {
            var cam = GetComponent<Camera>();
            if (cam != null)
            {
                cam.orthographic = true;
                cam.orthographicSize = orthographicSize;
            }
            Snap();
        }

        public void Snap()
        {
            yVelocity = 0f;   // otherwise the old follow speed carries over and the camera jolts
            shakeOffset = Vector3.zero;
            if (target == null) return;
            transform.position = new Vector3(target.position.x + xOffset, target.position.y + yOffset, transform.position.z);
        }

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 p = transform.position - shakeOffset;   // follow from the unshaken spot
            p.x = target.position.x + xOffset;
            p.y = Mathf.SmoothDamp(p.y, target.position.y + yOffset, ref yVelocity, ySmoothTime);
            float left = shakeUntil - Time.unscaledTime;
            shakeOffset = left > 0f ? (Vector3)(Random.insideUnitCircle * shakeAmount * Mathf.Clamp01(left / shakeSeconds)) : Vector3.zero;
            transform.position = p + shakeOffset;
        }

        // a short screen shake (the SPARTAN start: the shield shattering)
        static float shakeUntil = -1f, shakeAmount, shakeSeconds = 1f;
        Vector3 shakeOffset;

        /// <summary>Shakes the camera for a moment, fading out.</summary>
        public static void Shake(float amount, float seconds)
        {
            shakeAmount = amount;
            shakeSeconds = Mathf.Max(0.01f, seconds);
            shakeUntil = Time.unscaledTime + seconds;
        }
    }
}
