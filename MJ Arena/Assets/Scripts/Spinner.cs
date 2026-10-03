using UnityEngine;

namespace MJArena
{
    public class Spinner : MonoBehaviour
    {
        public float degreesPerSecond = -360f;

        void Update()
        {
            transform.Rotate(0f, 0f, degreesPerSecond * Time.deltaTime);
        }
    }
}
