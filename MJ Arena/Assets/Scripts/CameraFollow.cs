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
            if (target == null) return;
            transform.position = new Vector3(target.position.x + xOffset, target.position.y + yOffset, transform.position.z);
        }

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 p = transform.position;
            p.x = target.position.x + xOffset;
            p.y = Mathf.SmoothDamp(p.y, target.position.y + yOffset, ref yVelocity, ySmoothTime);
            transform.position = p;
        }
    }
}
